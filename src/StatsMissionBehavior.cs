using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace FlorenceSkirmishTR
{
    /// <summary>
    /// Sunucu tarafı istatistik toplayıcı. Her multiplayer mission'a eklenir.
    /// bannerlord.gg profil + matchhistory sayfalarındaki tüm alanları üretir.
    /// </summary>
    public class StatsMissionBehavior : MissionBehavior
    {
        public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

        private FlorenceConfig Cfg => FlorenceConfig.Instance;

        // ---- iç veri yapıları ----------------------------------------------

        private class AgentInfo
        {
            public string Pid;
            public string Name;
            public BattleSideEnum Side;
        }

        private class HitRec
        {
            public string AttackerPid;
            public float Time;
            public float Damage;
            public HitCategory Cat;
            public bool WasKick;
            public bool WasCharge;   // at çarpması
            public bool WasMissile;
            public bool WasThrow;
            public bool WasCouchLike;
        }

        // agent.Index -> bilgi
        private readonly Dictionary<int, AgentInfo> _agents = new Dictionary<int, AgentInfo>();
        private readonly Dictionary<int, float> _spawnTimes = new Dictionary<int, float>();
        // kurban agent.Index -> aldığı vuruşlar (asist + ledge attribution için)
        private readonly Dictionary<int, List<HitRec>> _victimHits = new Dictionary<int, List<HitRec>>();
        private readonly Dictionary<string, float> _lastKillTime = new Dictionary<string, float>();

        // set içi istatistikler: pid -> stats
        private Dictionary<string, PlayerSegmentStats> _setStats = new Dictionary<string, PlayerSegmentStats>();
        private readonly Dictionary<string, PlayerMatchEntry> _entries = new Dictionary<string, PlayerMatchEntry>();

        // set/round takibi
        private MultiplayerRoundController _roundController;
        private readonly List<SetRecord> _sets = new List<SetRecord>();
        private SetRecord _currentSet;
        private int _setIndex;
        private int _roundIndexInSet;
        private float _roundStartTime;
        private Dictionary<string, BattleSideEnum> _sidePrevRound = new Dictionary<string, BattleSideEnum>();
        private readonly Dictionary<string, BattleSideEnum> _sideThisSetMajority = new Dictionary<string, BattleSideEnum>();
        private readonly Dictionary<BattleSideEnum, long> _setDeathsBySide = new Dictionary<BattleSideEnum, long>();
        private readonly HashSet<string> _spawnedThisRound = new HashSet<string>();

        // maç boyu kill matrisi: killerPid -> (victimPid -> count)
        private readonly Dictionary<string, Dictionary<string, long>> _killMatrix =
            new Dictionary<string, Dictionary<string, long>>();
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>();

        // canlı kill akışı (bot embed'i için)
        private readonly List<string> _killFeedList = new List<string>();
        public IReadOnlyList<string> KillFeed => _killFeedList;
        public string FirstBlood { get; private set; }

        // set sonuçları: (setIndex, pid, culture, won/lost)
        private readonly List<Tuple<string, string, bool>> _factionSetResults =
            new List<Tuple<string, string, bool>>();

        private DateTime _matchStartUtc;
        private float _missionStartTime;
        private bool _finalized;

        private float Now => Mission.CurrentTime;

        // ---- yaşam döngüsü --------------------------------------------------

        public override void AfterStart()
        {
            _matchStartUtc = DateTime.UtcNow;
            _missionStartTime = Now;

            _roundController = Mission.GetMissionBehavior<MultiplayerRoundController>();
            if (_roundController != null)
            {
                _roundController.OnRoundStarted += OnRoundStarted;
                _roundController.OnPostRoundEnded += OnPostRoundEnded;
                FLog.Info("Round controller bulundu, set/round takibi aktif.");
            }
            else
            {
                // Round'suz modlar (TDM vb.): her şey tek set olarak akar.
                OpenNewSet();
                FLog.Info("Round controller yok, tek segment modu.");
            }

            FLog.Info(FLog.Build + " mission takibi başladı. Harita: " + Mission.SceneName);
            MatchDirector.Instance.OnMissionStarted(this);
        }

        public override void OnRemoveBehavior()
        {
            try { FinalizeMatch("OnRemoveBehavior"); }
            catch (Exception e) { FLog.Warn("Finalize hatası: " + e); }

            if (_roundController != null)
            {
                _roundController.OnRoundStarted -= OnRoundStarted;
                _roundController.OnPostRoundEnded -= OnPostRoundEnded;
            }
            base.OnRemoveBehavior();
        }

        public override void OnMissionTick(float dt)
        {
            base.OnMissionTick(dt);
            try { MatchDirector.Instance.Tick(Mission, Now); }
            catch (Exception e) { FLog.Verbose("Tick: " + e.Message); }
        }

        // ---- round / set ----------------------------------------------------

        private void OnRoundStarted()
        {
            _roundStartTime = Now;
            _spawnedThisRound.Clear();
            _victimHits.Clear();
            _lastKillTime.Clear();

            // Bu round oyuncu -> taraf haritası
            var sidesNow = new Dictionary<string, BattleSideEnum>();
            foreach (NetworkCommunicator peer in GameNetwork.NetworkPeers)
            {
                var mp = peer.GetComponent<MissionPeer>();
                if (mp?.Team == null) continue;
                var pid = peer.VirtualPlayer.Id.ToString();
                sidesNow[pid] = mp.Team.Side;
                _names[pid] = peer.UserName;
            }

            // Set değişimi tespiti: ortak oyuncuların çoğunluğu taraf değiştirdiyse yeni set.
            if (_currentSet == null)
            {
                OpenNewSet();
            }
            else if (_sidePrevRound.Count > 0)
            {
                int common = 0, changed = 0;
                foreach (var kv in sidesNow)
                {
                    if (_sidePrevRound.TryGetValue(kv.Key, out var prevSide))
                    {
                        common++;
                        if (prevSide != kv.Value) changed++;
                    }
                }
                if (common > 0 && changed * 2 > common && _currentSet.Rounds.Count > 0)
                {
                    CloseCurrentSet();
                    OpenNewSet();
                    FLog.Info("Taraf değişimi tespit edildi → yeni set #" + _setIndex);
                }
            }

            _sidePrevRound = sidesNow;

            // Set boyunca oyuncunun baskın tarafını kaydet (KP hesabı için)
            foreach (var kv in sidesNow)
                _sideThisSetMajority[kv.Key] = kv.Value;

            _roundIndexInSet++;
            FLog.Verbose($"Round başladı: set {_setIndex}, round {_roundIndexInSet}");
        }

        private void OnPostRoundEnded()
        {
            if (_currentSet == null) return;

            var winner = BattleSideEnum.None;
            try { winner = _roundController.RoundWinner; }
            catch (Exception e) { FLog.Warn("RoundWinner okunamadı: " + e.Message); }

            _currentSet.Rounds.Add(new RoundRecord
            {
                Index = _roundIndexInSet,
                WinnerSide = winner.ToString(),
                DurationSeconds = Now - _roundStartTime
            });

            if (winner == BattleSideEnum.Attacker) _currentSet.AttackerRoundWins++;
            else if (winner == BattleSideEnum.Defender) _currentSet.DefenderRoundWins++;
            else _currentSet.Draws++;

            // Round W/D/L + hayatta kalanların yaşam süresi
            foreach (var pid in _spawnedThisRound)
            {
                var st = GetStats(pid);
                st.RoundsPlayed++;
                if (winner == BattleSideEnum.None) st.RoundsDraw++;
                else if (_sideThisSetMajority.TryGetValue(pid, out var side) && side == winner) st.RoundsWon++;
                else st.RoundsLost++;
            }

            // Round bitti, hâlâ yaşayanların spawn süresini kapat
            foreach (var kv in _spawnTimes.ToList())
            {
                if (_agents.TryGetValue(kv.Key, out var info))
                    GetStats(info.Pid).LifespanSeconds += Now - kv.Value;
            }
            _spawnTimes.Clear();

            FLog.Verbose($"Round bitti: kazanan {winner}. Set skoru A{_currentSet.AttackerRoundWins}-D{_currentSet.DefenderRoundWins}");
            MatchDirector.Instance.OnRoundEnded(winner);
        }

        private void OpenNewSet()
        {
            _setIndex++;
            _roundIndexInSet = 0;
            _setStats = new Dictionary<string, PlayerSegmentStats>();
            _setDeathsBySide.Clear();
            _setDeathsBySide[BattleSideEnum.Attacker] = 0;
            _setDeathsBySide[BattleSideEnum.Defender] = 0;
            _sideThisSetMajority.Clear();

            string cul1 = "", cul2 = "";
            try
            {
                cul1 = MultiplayerOptions.OptionType.CultureTeam1.GetStrValue();
                cul2 = MultiplayerOptions.OptionType.CultureTeam2.GetStrValue();
            }
            catch { /* opsiyonel */ }

            // Not: Team1=Attacker, Team2=Defender varsayımı (native skirmish düzeni).
            _currentSet = new SetRecord
            {
                Index = _setIndex,
                AttackerCulture = cul1,
                DefenderCulture = cul2
            };
            _sets.Add(_currentSet);
        }

        private void CloseCurrentSet()
        {
            if (_currentSet == null) return;

            // Set istatistiklerini maç girdilerine yaz + KP payda doldur
            var winnerSide = _currentSet.AttackerRoundWins > _currentSet.DefenderRoundWins
                ? BattleSideEnum.Attacker
                : _currentSet.DefenderRoundWins > _currentSet.AttackerRoundWins
                    ? BattleSideEnum.Defender
                    : BattleSideEnum.None;

            foreach (var kv in _setStats)
            {
                var pid = kv.Key;
                var st = kv.Value;
                var entry = GetEntry(pid);

                var side = _sideThisSetMajority.TryGetValue(pid, out var s) ? s : BattleSideEnum.None;
                var enemySide = side == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker;
                st.EnemyDeathsInSegment = _setDeathsBySide.TryGetValue(enemySide, out var d) ? d : 0;

                st.Score = st.Damage.Total * Cfg.ScoreDamageWeight
                         + st.TotalKills * Cfg.ScoreKillWeight
                         + st.Assists * Cfg.ScoreAssistWeight;

                entry.SideBySet[_currentSet.Index] = side.ToString();
                var culture = side == BattleSideEnum.Attacker ? _currentSet.AttackerCulture
                            : side == BattleSideEnum.Defender ? _currentSet.DefenderCulture : "";
                entry.CultureBySet[_currentSet.Index] = culture;
                entry.Sets[_currentSet.Index] = st;
                entry.Total.Merge(st);

                if (winnerSide != BattleSideEnum.None && side != BattleSideEnum.None && !string.IsNullOrEmpty(culture))
                    _factionSetResults.Add(Tuple.Create(pid, culture, side == winnerSide));
            }

            _currentSet = null;
        }

        // ---- olaylar --------------------------------------------------------

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (agent == null || !agent.IsHuman) return;
            var mp = agent.MissionPeer;
            var peer = mp?.GetNetworkPeer();
            if (peer == null) return; // bot vb. takip edilmez

            var pid = peer.VirtualPlayer.Id.ToString();
            _agents[agent.Index] = new AgentInfo
            {
                Pid = pid,
                Name = peer.UserName,
                Side = agent.Team?.Side ?? BattleSideEnum.None
            };
            _names[pid] = peer.UserName;
            _spawnTimes[agent.Index] = Now;
            _spawnedThisRound.Add(pid);
            GetStats(pid).SpawnCount++;
            MatchDirector.Instance.OnAgentSpawned(agent, peer);
        }

        public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent,
            WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit,
            in Blow blow, in AttackCollisionData collisionData,
            float damagedHp, float hitDistance, float shotDifficulty)
        {
            if (affectedAgent == null || affectorAgent == null) return;
            if (affectedAgent == affectorAgent) return;

            // At çarpması: affector at olabilir → binicisine yaz
            bool wasCharge = false;
            var attacker = affectorAgent;
            if (attacker.IsMount)
            {
                wasCharge = true;
                attacker = attacker.RiderAgent;
                if (attacker == null) return;
            }
            if (!_agents.TryGetValue(attacker.Index, out var atkInfo)) return;
            var atkStats = GetStats(atkInfo.Pid);

            bool missile = blow.IsMissile;
            bool isThrow = missile && attackerWeapon != null && IsThrowClass(attackerWeapon.WeaponClass);
            var cat = ResolveCategory(attacker.HasMount, missile, isThrow);
            long dmg = (long)Math.Round(damagedHp);

            // ---- kurban AT ise: at hasarı kovaları ----
            if (affectedAgent.IsMount)
            {
                if (dmg <= 0) return;
                var horseTeam = affectedAgent.Team ?? affectedAgent.RiderAgent?.Team;
                bool friendlyHorse = horseTeam != null && attacker.Team != null && horseTeam == attacker.Team;
                if (friendlyHorse)
                {
                    atkStats.FriendlyHorseDamage += dmg;
                    var riderInfo = affectedAgent.RiderAgent != null &&
                                    _agents.TryGetValue(affectedAgent.RiderAgent.Index, out var ri) ? ri : null;
                    if (riderInfo != null) GetStats(riderInfo.Pid).FriendlyHorseDamageReceived += dmg;
                }
                else
                {
                    atkStats.EnemyHorseDamage += dmg;
                }
                return;
            }

            // ---- kurban insan ----
            _agents.TryGetValue(affectedAgent.Index, out var vicInfo);
            bool friendly = attacker.Team != null && affectedAgent.Team != null &&
                            attacker.Team == affectedAgent.Team;

            // Tekme sayacı (hasarsız da olsa isabet ise say)
            bool wasKick = blow.AttackType == AgentAttackType.Kick;
            if (wasKick && !friendly) atkStats.HitKicks++;

            // Menzilli isabet muhasebesi
            if (missile && !friendly)
            {
                bool shieldBlocked = collisionData.AttackBlockedWithShield;
                if (isThrow)
                {
                    if (shieldBlocked) atkStats.ShieldHitsT++;
                    else
                    {
                        atkStats.HitsT++;
                        if (blow.VictimBodyPart == BoneBodyPartType.Head) atkStats.HeadshotsT++;
                    }
                }
                else
                {
                    if (shieldBlocked) atkStats.ShieldHitsAB++;
                    else
                    {
                        atkStats.HitsAB++;
                        if (blow.VictimBodyPart == BoneBodyPartType.Head) atkStats.HeadshotsAB++;
                    }
                }
            }

            if (dmg > 0)
            {
                if (friendly)
                {
                    atkStats.TeamDamage.Add(cat, dmg);
                    if (vicInfo != null) GetStats(vicInfo.Pid).TeamDamageReceived.Add(cat, dmg);
                }
                else
                {
                    atkStats.Damage.Add(cat, dmg);

                    // One-hit: tam candan tek vuruşta ölüm
                    if (vicInfo != null && damagedHp >= affectedAgent.HealthLimit * 0.99f)
                    {
                        atkStats.OneHits++;
                        GetStats(vicInfo.Pid).GotOneHit++;
                    }
                }
            }

            // Kurbanın vuruş geçmişine ekle (asist / ledge / kill kategorisi için)
            if (vicInfo != null)
            {
                if (!_victimHits.TryGetValue(affectedAgent.Index, out var list))
                {
                    list = new List<HitRec>();
                    _victimHits[affectedAgent.Index] = list;
                }
                // Couch heuristiği: atlı + polearm + eşik üstü tek vuruş hasarı.
                bool couchLike = !missile && attacker.HasMount && attackerWeapon != null &&
                                 IsPolearm(attackerWeapon.WeaponClass) &&
                                 damagedHp >= Cfg.CouchDamageThreshold;

                list.Add(new HitRec
                {
                    AttackerPid = atkInfo.Pid,
                    Time = Now,
                    Damage = damagedHp,
                    Cat = cat,
                    WasKick = wasKick,
                    WasCharge = wasCharge,
                    WasMissile = missile,
                    WasThrow = isThrow,
                    WasCouchLike = couchLike
                });
                if (list.Count > 64) list.RemoveAt(0);
            }
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex,
            Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            if (shooterAgent == null) return;
            if (!_agents.TryGetValue(shooterAgent.Index, out var info)) return;

            try
            {
                var mw = shooterAgent.Equipment[weaponIndex];
                if (mw.IsEmpty) return;
                var wc = mw.CurrentUsageItem?.WeaponClass ?? WeaponClass.Undefined;
                var st = GetStats(info.Pid);
                if (wc == WeaponClass.Bow || wc == WeaponClass.Crossbow) st.ShotsAB++;
                else if (IsThrowClass(wc)) st.ShotsT++;
            }
            catch (Exception e) { FLog.Verbose("ShootMissile okunamadı: " + e.Message); }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent,
            AgentState agentState, KillingBlow blow)
        {
            if (affectedAgent == null) return;

            if (affectedAgent.IsMount)
            {
                _victimHits.Remove(affectedAgent.Index);
                return;
            }

            if (!_agents.TryGetValue(affectedAgent.Index, out var vicInfo))
                return; // takip edilmeyen (bot vb.)

            // Ölüm değil, sadece mission'dan çıkarılma olabilir (round temizliği)
            bool isDeath = agentState == AgentState.Killed || agentState == AgentState.Unconscious;

            var vicStats = GetStats(vicInfo.Pid);

            // Yaşam süresi
            if (_spawnTimes.TryGetValue(affectedAgent.Index, out var spawnT))
            {
                vicStats.LifespanSeconds += Now - spawnT;
                _spawnTimes.Remove(affectedAgent.Index);
            }

            _victimHits.TryGetValue(affectedAgent.Index, out var hits);

            if (isDeath)
            {
                // Öldüreni çöz (at ise binicisi)
                var killer = affectorAgent;
                if (killer != null && killer.IsMount) killer = killer.RiderAgent;
                AgentInfo killerInfo = null;
                if (killer != null) _agents.TryGetValue(killer.Index, out killerInfo);

                bool selfOrEnv = killer == null || killer == affectedAgent ||
                                 (killerInfo != null && killerInfo.Pid == vicInfo.Pid);

                HitRec lastEnemyHit = null;
                if (hits != null)
                    lastEnemyHit = hits.LastOrDefault(h =>
                        h.AttackerPid != vicInfo.Pid &&
                        Now - h.Time <= Cfg.LedgeAttributionSeconds);

                if (selfOrEnv)
                {
                    if (lastEnemyHit != null)
                    {
                        // Uçurumdan düşürme / itme killi → son vurucuya yaz
                        killerInfo = new AgentInfo { Pid = lastEnemyHit.AttackerPid };
                        var ks = GetStats(lastEnemyHit.AttackerPid);
                        if (lastEnemyHit.WasKick) ks.KickedOffLedge++;
                        else if (lastEnemyHit.WasThrow) ks.ThrewOffLedge++;
                        else if (lastEnemyHit.WasMissile) ks.ShotOffLedge++;
                        else ks.HitOffLedge++;
                        RegisterKill(lastEnemyHit.AttackerPid, vicInfo, vicStats, lastEnemyHit, hits);
                    }
                    else
                    {
                        vicStats.Suicides++;
                    }
                }
                else if (killerInfo != null)
                {
                    // Öldürücü vuruşun kategorisi: killerdan gelen son kayıt; yoksa anlık türet
                    var killingHit = hits?.LastOrDefault(h => h.AttackerPid == killerInfo.Pid);
                    if (killingHit == null)
                    {
                        killingHit = new HitRec
                        {
                            AttackerPid = killerInfo.Pid,
                            Time = Now,
                            Cat = ResolveCategory(killer.HasMount, blow.IsMissile, false),
                            WasMissile = blow.IsMissile
                        };
                    }

                    bool friendly = killer.Team != null && affectedAgent.Team != null &&
                                    killer.Team == affectedAgent.Team;

                    if (friendly)
                    {
                        GetStats(killerInfo.Pid).Teamkills.Add(killingHit.Cat);
                        vicStats.DeathsByTeammates.Add(killingHit.Cat);
                    }
                    else
                    {
                        RegisterKill(killerInfo.Pid, vicInfo, vicStats, killingHit, hits);
                    }
                }
            }

            _victimHits.Remove(affectedAgent.Index);
            _agents.Remove(affectedAgent.Index);
        }

        /// <summary>Düşman killi: kill/death/asist/KP/chain/couch/bump + kill matrisi.</summary>
        private void RegisterKill(string killerPid, AgentInfo vicInfo, PlayerSegmentStats vicStats,
            HitRec killingHit, List<HitRec> hits)
        {
            var ks = GetStats(killerPid);
            ks.Kills.Add(killingHit.Cat);
            vicStats.Deaths.Add(killingHit.Cat);

            if (killingHit.WasCharge) ks.HorseBumpKills++;
            if (killingHit.WasCouchLike) ks.CouchedKills++;

            // Zincir kill
            if (_lastKillTime.TryGetValue(killerPid, out var lastT) &&
                Now - lastT <= Cfg.ChainKillWindowSeconds)
                ks.ChainKills++;
            _lastKillTime[killerPid] = Now;

            // Kill matrisi (nemesis / victims)
            if (!_killMatrix.TryGetValue(killerPid, out var row))
            {
                row = new Dictionary<string, long>();
                _killMatrix[killerPid] = row;
            }
            row.TryGetValue(vicInfo.Pid, out var c);
            row[vicInfo.Pid] = c + 1;

            _names.TryGetValue(killerPid, out var kn);
            _names.TryGetValue(vicInfo.Pid, out var vn);
            var feedLine = (kn ?? killerPid) + " \u2192 " + (vn ?? vicInfo.Pid);
            _killFeedList.Add(feedLine);
            if (_killFeedList.Count > 12) _killFeedList.RemoveAt(0);
            if (FirstBlood == null) FirstBlood = feedLine;

            // Asistler
            var participants = new HashSet<string> { killerPid };
            if (hits != null)
            {
                var dmgByAttacker = new Dictionary<string, float>();
                foreach (var h in hits)
                {
                    if (h.AttackerPid == killerPid || h.AttackerPid == vicInfo.Pid) continue;
                    if (Now - h.Time > Cfg.AssistWindowSeconds) continue;
                    dmgByAttacker.TryGetValue(h.AttackerPid, out var d);
                    dmgByAttacker[h.AttackerPid] = d + h.Damage;
                }
                foreach (var kv in dmgByAttacker)
                {
                    if (kv.Value < Cfg.MinAssistDamage) continue;
                    GetStats(kv.Key).Assists++;
                    participants.Add(kv.Key);
                }
            }

            foreach (var pid in participants)
                GetStats(pid).ParticipatedEnemyDeaths++;

            // KP paydası: kurbanın tarafındaki ölüm sayısı
            var vSide = _sideThisSetMajority.TryGetValue(vicInfo.Pid, out var s) ? s : vicInfo.Side;
            if (_setDeathsBySide.ContainsKey(vSide)) _setDeathsBySide[vSide]++;
        }

        // ---- maç sonu -------------------------------------------------------

        private void FinalizeMatch(string reason)
        {
            if (_finalized) return;
            _finalized = true;

            CloseCurrentSet();

            if (_entries.Count == 0 && _setStats.Count == 0)
            {
                FLog.Info("Kaydedilecek istatistik yok (" + reason + ").");
                return;
            }

            // Round'suz modda set hiç kapanmamış olabilir
            if (_setStats.Count > 0 && _sets.Count > 0 && _sets.Last().Rounds.Count == 0)
                CloseCurrentSet();

            string serverName = "", gameType = "";
            try { serverName = MultiplayerOptions.OptionType.ServerName.GetStrValue(); } catch { }
            try { gameType = MultiplayerOptions.OptionType.GameType.GetStrValue(); } catch { }

            var record = new MatchRecord
            {
                MatchId = _matchStartUtc.ToString("yyyyMMdd_HHmmss"),
                ServerName = serverName,
                Map = Mission.SceneName,
                GameType = gameType,
                StartUtc = _matchStartUtc,
                EndUtc = DateTime.UtcNow,
                DurationSeconds = Now - _missionStartTime,
                Sets = _sets,
                Players = _entries.Values.ToList()
            };

            foreach (var e in record.Players)
                if (_names.TryGetValue(e.PlayerId, out var n)) e.Username = n;

            MatchDirector.Instance.OnMissionFinished(record, _killMatrix, _names, _factionSetResults);

            FLog.Info($"Maç kaydedildi ({reason}): {record.Players.Count} oyuncu, {record.Sets.Count} set, {record.DurationSeconds:F0} sn.");
        }

        // ---- yardımcılar ----------------------------------------------------

        private PlayerSegmentStats GetStats(string pid)
        {
            if (!_setStats.TryGetValue(pid, out var st))
            {
                st = new PlayerSegmentStats();
                _setStats[pid] = st;
                GetEntry(pid);
            }
            return st;
        }

        private PlayerMatchEntry GetEntry(string pid)
        {
            if (!_entries.TryGetValue(pid, out var e))
            {
                _names.TryGetValue(pid, out var name);
                e = new PlayerMatchEntry { PlayerId = pid, Username = name ?? pid };
                _entries[pid] = e;
            }
            return e;
        }

        private static HitCategory ResolveCategory(bool mounted, bool missile, bool isThrow)
        {
            if (mounted)
                return missile ? (isThrow ? HitCategory.MountedThrowing : HitCategory.MountedRanged)
                               : HitCategory.MountedMelee;
            return missile ? (isThrow ? HitCategory.Throwing : HitCategory.Ranged)
                           : HitCategory.Melee;
        }

        private static bool IsThrowClass(WeaponClass wc) =>
            wc == WeaponClass.Javelin || wc == WeaponClass.ThrowingAxe ||
            wc == WeaponClass.ThrowingKnife || wc == WeaponClass.Stone;

        private static bool IsPolearm(WeaponClass wc) =>
            wc == WeaponClass.OneHandedPolearm || wc == WeaponClass.TwoHandedPolearm ||
            wc == WeaponClass.LowGripPolearm;

        // =====================================================================
        //  Canlı yayın / snapshot API'si (FlatAdapter & Director kullanır)
        // =====================================================================

        public class LiveRow
        {
            public string Pid;
            public string Name;
            public long Kills, Deaths, Assists, TeamKills, Damage;
            public double Score;
            public int Ping;
        }

        /// <summary>Mevcut mission'ın anlık satırları (kapanmış setler + aktif set toplamı).</summary>
        public List<LiveRow> BuildLiveRows()
        {
            var cfg = FlorenceConfig.Instance;
            var pings = new Dictionary<string, int>();
            try
            {
                foreach (NetworkCommunicator peer in GameNetwork.NetworkPeers)
                    pings[peer.VirtualPlayer.Id.ToString()] = (int)peer.AveragePingInMilliseconds;
            }
            catch { }

            var rows = new List<LiveRow>();
            var pids = new HashSet<string>(_entries.Keys);
            foreach (var k in _setStats.Keys) pids.Add(k);

            foreach (var pid in pids)
            {
                var total = new PlayerSegmentStats();
                if (_entries.TryGetValue(pid, out var e)) total.Merge(e.Total);
                if (_setStats.TryGetValue(pid, out var cur)) total.Merge(cur);
                _names.TryGetValue(pid, out var name);

                rows.Add(new LiveRow
                {
                    Pid = pid,
                    Name = name ?? pid,
                    Kills = total.Kills.Total,
                    Deaths = total.Deaths.Total + total.Suicides,
                    Assists = total.Assists,
                    TeamKills = total.Teamkills.Total,
                    Damage = total.Damage.Total,
                    Score = total.Damage.Total * cfg.ScoreDamageWeight
                          + total.Kills.Total * cfg.ScoreKillWeight
                          + total.Assists * cfg.ScoreAssistWeight,
                    Ping = pings.TryGetValue(pid, out var p) ? p : 0
                });
            }
            return rows;
        }

        /// <summary>Mission'ı KAPATMADAN mevcut verinin MatchRecord kopyasını üretir.</summary>
        public MatchRecord SnapshotRecord()
        {
            var rec = new MatchRecord
            {
                MatchId = _matchStartUtc.ToString("yyyyMMdd_HHmmss"),
                ServerName = FlorenceConfig.Instance.LobbyName,
                Map = Mission?.SceneName ?? "?",
                GameType = "Skirmish",
                StartUtc = _matchStartUtc,
                EndUtc = DateTime.UtcNow,
                DurationSeconds = Now - _missionStartTime,
                Sets = _sets.ToList()
            };
            var pids = new HashSet<string>(_entries.Keys);
            foreach (var k in _setStats.Keys) pids.Add(k);
            foreach (var pid in pids)
            {
                _names.TryGetValue(pid, out var name);
                var entry = new PlayerMatchEntry { PlayerId = pid, Username = name ?? pid };
                if (_entries.TryGetValue(pid, out var e))
                {
                    foreach (var kv in e.Sets) entry.Sets[kv.Key] = kv.Value;
                    foreach (var kv in e.SideBySet) entry.SideBySet[kv.Key] = kv.Value;
                    foreach (var kv in e.CultureBySet) entry.CultureBySet[kv.Key] = kv.Value;
                    entry.Total.Merge(e.Total);
                }
                if (_setStats.TryGetValue(pid, out var cur)) entry.Total.Merge(cur);
                rec.Players.Add(entry);
            }
            return rec;
        }

        // Konsoldan durum: florence.status
        public string StatusText()
        {
            return $"FLRC-STATS: {_entries.Count} oyuncu, set {_setIndex}, round {_roundIndexInSet}, " +
                   $"takipte {_agents.Count} agent.";
        }
    }
}
