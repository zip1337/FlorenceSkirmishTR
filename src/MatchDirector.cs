using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace PublicSkirmish
{
    /// <summary>
    /// Mission'lar ARASINDA yaşayan tekil maç beyni.
    /// Fazlar: Idle -> Set1 (3 round) -> Set2 (kültür swap, 3 round)
    ///         -> [3-3 ise] Golden (aynı map, vlandia-vlandia, piyade, 1 round) -> Done.
    /// Beraberlik yok: kazanan her zaman belirlenir.
    /// State diske yazılır (Data/active_match.json) — DS restart'ında kurtarılır.
    /// </summary>
    public class MatchDirector
    {
        public enum Phase { Idle, WaitingMap, Set1, Set2Pending, Set2, GoldenPending, Golden, Done }

        private static MatchDirector _instance;
        public static MatchDirector Instance => _instance ?? (_instance = new MatchDirector());

        private static string StatePath => Path.Combine(SkirmishConfig.DataDir, "active_match.json");

        // ---- roster modeli (bottan gelen) ----
        public class RosterRow
        {
            public string DiscordId;
            public string DisplayName;
            public string Team;        // "A" | "B"
            public string Class;
            public string VerifyCode;
            public string PlayerId;    // biliniyorsa bot gönderir; !dogrula ile bağlanır
            public bool Verified;
        }

        public class MatchState
        {
            public long GameId;
            public string Map;
            public string CultureA;
            public string CultureB;
            public string TeamNameA;
            public string TeamNameB;
            public Phase Phase = Phase.Idle;
            public int RoundsInPhase;
            public int ScoreA;
            public int ScoreB;
            public List<RosterRow> Roster = new List<RosterRow>();
            public DateTime StartedUtc;
        }

        public MatchState M { get; private set; }
        public bool HasMatch => M != null && M.Phase != Phase.Idle && M.Phase != Phase.Done;

        private StatsMissionBehavior _behavior;                 // aktif mission'ın toplayıcısı
        private readonly List<MatchRecord> _phaseRecords = new List<MatchRecord>();
        private readonly Dictionary<string, Dictionary<string, long>> _killMatrixAll =
            new Dictionary<string, Dictionary<string, long>>();
        private readonly Dictionary<string, string> _namesAll = new Dictionary<string, string>();
        private readonly List<Tuple<string, string, bool>> _factionAll =
            new List<Tuple<string, string, bool>>();
        private float _lastEnforce;
        private float _lastLive;
        private readonly Dictionary<string, float> _lastWhisper = new Dictionary<string, float>();

        private MatchDirector()
        {
            TryRestore();
        }

        // =====================================================================
        //  BOT -> MOD  (BotLink çağırır)
        // =====================================================================

        /// <summary>POST /match — roster kilidi. Aynı gameId tekrar gelirse idempotent güncelleme.</summary>
        public string LoadRoster(JObject body)
        {
            var gameId = body.Value<long?>("gameId") ?? 0;
            if (M != null && HasMatch && M.GameId != gameId)
                return JsonError("busy", "Aktif maç var: #" + M.GameId);

            var m = (M != null && M.GameId == gameId) ? M : new MatchState();
            m.GameId = gameId;
            m.Map = body.Value<string>("map") ?? m.Map;
            m.CultureA = (body.Value<string>("cultureA") ?? m.CultureA ?? "vlandia").ToLowerInvariant();
            m.CultureB = (body.Value<string>("cultureB") ?? m.CultureB ?? "battania").ToLowerInvariant();
            m.TeamNameA = body.Value<string>("teamNameA") ?? m.TeamNameA ?? "Team A";
            m.TeamNameB = body.Value<string>("teamNameB") ?? m.TeamNameB ?? "Team B";
            m.StartedUtc = m.StartedUtc == default ? DateTime.UtcNow : m.StartedUtc;

            var players = body["players"] as JArray;
            if (players != null)
            {
                var fresh = new List<RosterRow>();
                foreach (var p in players)
                {
                    var row = new RosterRow
                    {
                        DiscordId = p.Value<string>("discordId"),
                        DisplayName = p.Value<string>("displayName") ?? "?",
                        Team = (p.Value<string>("team") ?? "A").ToUpperInvariant(),
                        Class = p.Value<string>("class"),
                        VerifyCode = p.Value<string>("verifyCode"),
                        PlayerId = p.Value<string>("playerId"),
                        Verified = !string.IsNullOrEmpty(p.Value<string>("playerId"))
                    };
                    // Önceki roster'daki doğrulama durumunu koru (idempotent tekrar POST)
                    var old = m.Roster.FirstOrDefault(r => r.DiscordId == row.DiscordId);
                    if (old != null && old.Verified && string.IsNullOrEmpty(row.PlayerId))
                    { row.PlayerId = old.PlayerId; row.Verified = true; }
                    fresh.Add(row);
                }
                m.Roster = fresh;
            }

            var wasIdle = M == null || !HasMatch;
            M = m;
            if (wasIdle)
            {
                _phaseRecords.Clear(); _killMatrixAll.Clear(); _namesAll.Clear(); _factionAll.Clear();
                m.Phase = Phase.WaitingMap;
                m.RoundsInPhase = 0; m.ScoreA = 0; m.ScoreB = 0;
                ApplyNextMapOptions(m.Map, m.CultureA, m.CultureB, SkirmishConfig.Instance.RoundsPerSet);
                // Yanlış haritada boş mission dönüyorsa kes, kilitli haritaya geçsin
                TryEndCurrentMission("roster kilidi — kilitli haritaya geçiş");
            }
            Persist();
            FLog.Info($"Roster kilitlendi: Game #{m.GameId} {m.Map} {m.CultureA} vs {m.CultureB} ({m.Roster.Count} oyuncu)");
            return JsonConvert.SerializeObject(new { ok = true, gameId = m.GameId, phase = M.Phase.ToString() });
        }

        /// <summary>POST /match/end — bot zorla bitirdi.</summary>
        public string ForceEnd(string reason)
        {
            if (M == null || !HasMatch)
                return JsonConvert.SerializeObject(new { ok = true, note = "aktif maç yok" });
            FLog.Info("Maç bot tarafından sonlandırıldı: " + reason);
            FinishMatch(forced: true, reasonText: reason ?? "forced");
            return JsonConvert.SerializeObject(new { ok = true });
        }

        public string HealthJson()
        {
            return JsonConvert.SerializeObject(new
            {
                ok = true,
                service = LegacyData.OldModuleId, // bot sözleşmesi: mevcut botlar bu değeri bekliyor olabilir
                build = FLog.Build,
                lobby = SkirmishConfig.Instance.LobbyId,
                gameId = M?.GameId ?? 0,
                phase = (M?.Phase ?? Phase.Idle).ToString(),
                scoreA = M?.ScoreA ?? 0,
                scoreB = M?.ScoreB ?? 0,
                missionLive = _behavior != null
            });
        }

        // =====================================================================
        //  MISSION -> DIRECTOR  (StatsMissionBehavior çağırır)
        // =====================================================================

        public void OnMissionStarted(StatsMissionBehavior behavior)
        {
            _behavior = behavior;
            _lastEnforce = 0; _lastLive = 0;
            if (M == null) return;

            switch (M.Phase)
            {
                case Phase.WaitingMap:
                    M.Phase = Phase.Set1; M.RoundsInPhase = 0;
                    Announcer.Broadcast($"⚔ Game #{M.GameId} — {M.TeamNameA} vs {M.TeamNameB} | Set 1 başlıyor. İyi maçlar!");
                    Announcer.Broadcast($"{FLog.Build} • {FLog.Credit}");
                    break;
                case Phase.Set2Pending:
                    M.Phase = Phase.Set2; M.RoundsInPhase = 0;
                    Announcer.Broadcast($"🔁 Set 2 — kültürler değişti. Skor: {M.TeamNameA} {M.ScoreA} – {M.ScoreB} {M.TeamNameB}");
                    break;
                case Phase.GoldenPending:
                    M.Phase = Phase.Golden; M.RoundsInPhase = 0;
                    Announcer.Broadcast("🥇 ALTIN VURUŞ! 3-3 — aynı harita, Vlandia vs Vlandia, SADECE PİYADE.");
                    Announcer.Broadcast("Tek round groupfight. Roundu alan MAÇI alır. At ve menzilli silah yasak — ihlal eden oyundan düşürülür.");
                    break;
            }
            Persist();
        }

        /// <summary>Behavior her round bitişinde çağırır (kazanan taraf ile).</summary>
        public void OnRoundEnded(BattleSideEnum winnerSide)
        {
            if (M == null || !HasMatch || _behavior == null) return;
            if (M.Phase != Phase.Set1 && M.Phase != Phase.Set2 && M.Phase != Phase.Golden) return;

            M.RoundsInPhase++;

            var winnerTeam = SideToTeam(winnerSide, M.Phase); // "A" | "B" | null
            if (winnerTeam == "A") M.ScoreA++;
            else if (winnerTeam == "B") M.ScoreB++;
            // winnerSide None (round berabere) → skor değişmez; toplamda 3-3'e düşerse Altın Vuruş çözer.

            Announcer.Broadcast($"Skor: {M.TeamNameA} {M.ScoreA} – {M.ScoreB} {M.TeamNameB}");
            Persist();

            int perSet = SkirmishConfig.Instance.RoundsPerSet;

            if (M.Phase == Phase.Set1 && M.RoundsInPhase >= perSet)
            {
                M.Phase = Phase.Set2Pending;
                // Aynı harita, kültürler SWAP
                ApplyNextMapOptions(M.Map, M.CultureB, M.CultureA, perSet);
                Announcer.Broadcast("Set 1 bitti. Kültür değişimi için harita yeniden yükleniyor…");
                Persist();
                TryEndCurrentMission("set1 -> set2 geçişi");
            }
            else if (M.Phase == Phase.Set2 && M.RoundsInPhase >= perSet)
            {
                if (M.ScoreA != M.ScoreB)
                {
                    FinishMatch(forced: false, reasonText: "auto");
                }
                else
                {
                    M.Phase = Phase.GoldenPending;
                    var gc = SkirmishConfig.Instance.GoldenCulture;
                    ApplyNextMapOptions(M.Map, gc, gc, 1);
                    Announcer.Broadcast("3 – 3! ALTIN VURUŞ hazırlanıyor…");
                    Persist();
                    TryEndCurrentMission("set2 -> altın vuruş");
                }
            }
            else if (M.Phase == Phase.Golden && M.RoundsInPhase >= 1)
            {
                // Altın vuruşta round berabere biterse (teorik) skor eşit kalır;
                // FinishMatch son round kazananını ayrıca ele alır.
                if (winnerTeam == null)
                {
                    Announcer.Broadcast("Altın vuruş sonuçsuz — tekrar oynanıyor.");
                    M.RoundsInPhase = 0; // aynı mission'da bir round daha
                    return;
                }
                FinishMatch(forced: false, reasonText: "golden");
            }
        }

        /// <summary>Behavior mission kapanırken maç kaydını teslim eder.</summary>
        public void OnMissionFinished(MatchRecord record,
            Dictionary<string, Dictionary<string, long>> killMatrix,
            Dictionary<string, string> names,
            List<Tuple<string, string, bool>> factionResults)
        {
            _behavior = null;

            if (M == null || M.Phase == Phase.Idle)
            {
                // MM maçı yok — v2 gibi davran: tekil kayıt
                JsonStore.SaveMatch(record);
                JsonStore.MergeAggregates(record, killMatrix, names, factionResults);
                return;
            }

            // MM maçı: faz kaydını biriktir, maç sonunda birleşik yazılır
            _phaseRecords.Add(record);
            foreach (var kv in names) _namesAll[kv.Key] = kv.Value;
            foreach (var k in killMatrix)
            {
                if (!_killMatrixAll.TryGetValue(k.Key, out var row))
                    _killMatrixAll[k.Key] = row = new Dictionary<string, long>();
                foreach (var v in k.Value)
                { row.TryGetValue(v.Key, out var c); row[v.Key] = c + v.Value; }
            }
            _factionAll.AddRange(factionResults);
        }

        /// <summary>Behavior OnMissionTick'ten çağırır: takım zorlama + canlı yayın.</summary>
        public void Tick(Mission mission, float now)
        {
            if (M == null || !HasMatch || _behavior == null) return;

            if (now - _lastEnforce >= 2f)
            {
                _lastEnforce = now;
                EnforceTeams(mission, now);
            }
            if (now - _lastLive >= SkirmishConfig.Instance.LiveIntervalSeconds)
            {
                _lastLive = now;
                BotLink.PostLiveStats(FlatAdapter.BuildLive(this, _behavior));
            }
        }

        /// <summary>Golden fazında piyade dışı spawn'ları düşür.</summary>
        public void OnAgentSpawned(Agent agent, NetworkCommunicator peer)
        {
            if (M == null || M.Phase != Phase.Golden || agent == null || !agent.IsHuman) return;
            bool violation = agent.HasMount;
            if (!violation)
            {
                try
                {
                    for (var i = EquipmentIndex.WeaponItemBeginSlot; i < EquipmentIndex.NumAllWeaponSlots; i++)
                    {
                        var mw = agent.Equipment[i];
                        if (mw.IsEmpty) continue;
                        var wc = mw.CurrentUsageItem?.WeaponClass ?? WeaponClass.Undefined;
                        if (wc == WeaponClass.Bow || wc == WeaponClass.Crossbow) { violation = true; break; }
                    }
                }
                catch { }
            }
            if (violation)
            {
                Announcer.Broadcast($"⛔ {peer?.UserName ?? "Oyuncu"} — Altın Vuruş'ta sadece piyade! Oyundan düşürüldü.");
                try { agent.FadeOut(true, true); } catch (Exception e) { FLog.Warn("FadeOut: " + e.Message); }
            }
        }

        // =====================================================================
        //  DOĞRULAMA (ChatBehavior çağırır)
        // =====================================================================

        public bool TryVerify(NetworkCommunicator peer, string code)
        {
            if (M == null || peer == null || string.IsNullOrWhiteSpace(code)) return false;
            var pid = peer.VirtualPlayer.Id.ToString();

            var row = M.Roster.FirstOrDefault(r =>
                string.Equals(r.VerifyCode, code.Trim(), StringComparison.OrdinalIgnoreCase));
            if (row == null)
            {
                Announcer.Whisper(peer, "❌ Kod hatalı. DM'deki kodu kontrol et: !dogrula KOD");
                return false;
            }
            if (row.Verified && row.PlayerId != pid)
            {
                Announcer.Whisper(peer, "⚠ Bu kod başka bir hesaba bağlandı. Yöneticiye yaz.");
                return false;
            }

            row.PlayerId = pid;
            row.Verified = true;
            Persist();
            Announcer.Whisper(peer, $"✅ Doğrulandı! Takımın: {(row.Team == "A" ? M.TeamNameA : M.TeamNameB)}. Takımına taşınıyorsun.");
            BotLink.PostLink(row.DiscordId, pid, peer.UserName, M.GameId, SkirmishConfig.Instance.LobbyId);
            FLog.Info($"Doğrulama: {peer.UserName} -> {row.DisplayName} (Takım {row.Team})");
            return true;
        }

        public RosterRow FindByPlayerId(string pid) =>
            M?.Roster?.FirstOrDefault(r => r.Verified && r.PlayerId == pid);

        // =====================================================================
        //  iç işler
        // =====================================================================

        private void EnforceTeams(Mission mission, float now)
        {
            Team target;
            foreach (NetworkCommunicator peer in GameNetwork.NetworkPeers)
            {
                var mp = peer.GetComponent<MissionPeer>();
                if (mp == null) continue;
                var pid = peer.VirtualPlayer.Id.ToString();
                var row = FindByPlayerId(pid);

                if (row == null)
                {
                    // Roster dışı veya doğrulanmamış -> spectator hapsi
                    if (mp.Team != null && mp.Team != mission.SpectatorTeam)
                    {
                        try { mp.Team = mission.SpectatorTeam; } catch { }
                        WhisperThrottled(peer, now,
                            "Bu maç kilitli. DM'deki kod ile doğrulan: !dogrula KOD  (izleyici serbest)");
                    }
                    continue;
                }

                target = TeamForRosterSide(mission, row.Team);
                if (target != null && mp.Team != target)
                {
                    try { mp.Team = target; }
                    catch (Exception e) { FLog.Verbose("Team set: " + e.Message); }
                }
            }
        }

        private void WhisperThrottled(NetworkCommunicator peer, float now, string text)
        {
            var pid = peer.VirtualPlayer.Id.ToString();
            if (_lastWhisper.TryGetValue(pid, out var t) && now - t < 30f) return;
            _lastWhisper[pid] = now;
            Announcer.Whisper(peer, text);
        }

        /// <summary>Faz -> roster takımı hangi tarafta oynuyor. Set1: A=Attacker. Set2: swap. Golden: A=Attacker.</summary>
        public string SideToTeam(BattleSideEnum side, Phase phase)
        {
            if (side != BattleSideEnum.Attacker && side != BattleSideEnum.Defender) return null;
            bool aIsAttacker = phase != Phase.Set2;
            if (side == BattleSideEnum.Attacker) return aIsAttacker ? "A" : "B";
            return aIsAttacker ? "B" : "A";
        }

        private Team TeamForRosterSide(Mission mission, string rosterTeam)
        {
            bool aIsAttacker = M.Phase != Phase.Set2;
            bool wantAttacker = (rosterTeam == "A") == aIsAttacker;
            return wantAttacker ? mission.AttackerTeam : mission.DefenderTeam;
        }

        private void FinishMatch(bool forced, string reasonText)
        {
            if (M == null) return;
            var winner = M.ScoreA > M.ScoreB ? "A" : M.ScoreB > M.ScoreA ? "B" : null;
            if (winner == null && !forced)
            {
                FLog.Warn("FinishMatch skor eşit çağrıldı — bu olmamalıydı (Altın Vuruş kaçtı?).");
            }

            // Aktif mission'ı ŞİMDİ kapat: son setin puanı hesaplanır, kaydı ve kill matrisi
            // OnMissionFinished ile faz kayıtlarına eklenir. Finalize tek seferliktir; mission
            // sonradan kaldırılırken aynı bölüm ikinci kez kaydedilmez.
            var behavior = _behavior;
            try { behavior?.FinalizeMatch("maç sonu"); }
            catch (Exception e) { FLog.Warn("Maç sonu finalize hatası: " + e.Message); }
            _behavior = null;

            var combined = FlatAdapter.BuildCombinedRecord(this, _phaseRecords);
            var flat = FlatAdapter.BuildFinal(this, behavior, combined, winner, reasonText);

            JsonStore.SaveMatch(combined);
            JsonStore.MergeAggregates(combined, _killMatrixAll, _namesAll, _factionAll);
            BotLink.PostMatchResult(flat, combined, reasonText);

            var wName = winner == "A" ? M.TeamNameA : winner == "B" ? M.TeamNameB : "—";
            Announcer.Broadcast($"🏆 MAÇ BİTTİ! Kazanan: {wName}  ({M.ScoreA} – {M.ScoreB})");
            Announcer.Broadcast($"İstatistikler Discord'a gönderildi. {FLog.Credit}.");

            M.Phase = Phase.Done;
            Persist();
            TryEndCurrentMission("maç bitti");
            M = null;
            try { File.Delete(StatePath); } catch { }
        }

        private void ApplyNextMapOptions(string map, string culture1, string culture2, int rounds)
        {
            TrySetStr("Map", map);
            TrySetStr("CultureTeam1", culture1);
            TrySetStr("CultureTeam2", culture2);
            TrySetInt("RoundTotal", rounds);
            TrySetInt("RoundLimit", rounds);
            TrySetInt("NumberOfBotsTeam1", 0);
            TrySetInt("NumberOfBotsTeam2", 0);
            TrySetStr("GameType", "Skirmish");
        }

        /// <summary>Enum ismiyle sürüm-toleranslı option set (NextMapOptions).</summary>
        private static void TrySetStr(string optionName, string value)
        {
            try
            {
                if (Enum.TryParse<MultiplayerOptions.OptionType>(optionName, out var opt))
                    opt.SetValue(value, MultiplayerOptions.MultiplayerOptionsAccessMode.NextMapOptions);
            }
            catch (Exception e) { FLog.Verbose($"Option {optionName}: {e.Message}"); }
        }

        private static void TrySetInt(string optionName, int value)
        {
            try
            {
                if (Enum.TryParse<MultiplayerOptions.OptionType>(optionName, out var opt))
                    opt.SetValue(value, MultiplayerOptions.MultiplayerOptionsAccessMode.NextMapOptions);
            }
            catch (Exception e) { FLog.Verbose($"Option {optionName}: {e.Message}"); }
        }

        private static void TryEndCurrentMission(string why)
        {
            try
            {
                var mission = Mission.Current;
                if (mission == null) { FLog.Verbose("EndMission: aktif mission yok (" + why + ")"); return; }
                var lobby = mission.GetMissionBehavior<MissionLobbyComponent>();
                if (lobby != null)
                {
                    lobby.SetStateEndingAsServer();
                    FLog.Info("Mission sonlandırıldı: " + why);
                }
                else FLog.Warn("MissionLobbyComponent yok — mission elle bitmeli (" + why + ")");
            }
            catch (Exception e)
            {
                FLog.Warn("Mission sonlandırılamadı (" + why + "): " + e.Message);
            }
        }

        private void Persist()
        {
            try
            {
                Directory.CreateDirectory(SkirmishConfig.DataDir);
                File.WriteAllText(StatePath, JsonConvert.SerializeObject(M, Formatting.Indented));
            }
            catch (Exception e) { FLog.Warn("State yazılamadı: " + e.Message); }
        }

        private void TryRestore()
        {
            try
            {
                if (!File.Exists(StatePath)) return;
                M = JsonConvert.DeserializeObject<MatchState>(File.ReadAllText(StatePath));
                if (M != null && HasMatch)
                    FLog.Info($"Yarım kalan maç kurtarıldı: Game #{M.GameId} faz={M.Phase} skor {M.ScoreA}-{M.ScoreB}");
            }
            catch (Exception e) { FLog.Warn("State okunamadı: " + e.Message); M = null; }
        }

        private static string JsonError(string code, string msg) =>
            JsonConvert.SerializeObject(new { ok = false, error = code, message = msg });
    }
}
