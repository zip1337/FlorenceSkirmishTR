using System;
using System.Collections.Generic;
using System.Linq;

namespace FlorenceSkirmishTR
{
    /// <summary>Bot embed'lerinin okuduğu flat "stats" şeklini üretir (discordStats.js sözleşmesi).</summary>
    public static class FlatAdapter
    {
        public class FlatPlayer
        {
            public string Name;
            public string Team;      // "A" | "B"
            public long Kills, Deaths, Assists, TeamKills;
            public long DamageDealt;
            public long Score;
            public int PingMs;
            public bool IsSpectator;
        }

        /// <summary>Canlı snapshot: mevcut mission + önceki fazların toplamı Director skorlarıyla.</summary>
        public static object BuildLive(MatchDirector dir, StatsMissionBehavior behavior)
        {
            var m = dir.M;
            var rows = behavior?.BuildLiveRows() ?? new List<StatsMissionBehavior.LiveRow>();
            var players = MapRows(dir, rows);

            return new Dictionary<string, object>
            {
                ["GameId"] = m?.GameId,
                ["Map"] = m?.Map ?? "?",
                ["GameType"] = "Skirmish",
                ["Round"] = TotalRoundsPlayed(dir),
                ["RoundTotal"] = 6,
                ["AttackerScore"] = m?.ScoreA ?? 0,   // A takımı — bot 'A' harfiyle gösteriyor
                ["DefenderScore"] = m?.ScoreB ?? 0,
                ["CultureTeam1"] = PhaseCulture(dir, true),
                ["CultureTeam2"] = PhaseCulture(dir, false),
                ["LobbyName"] = FlorenceConfig.Instance.LobbyName,
                ["LobbyId"] = FlorenceConfig.Instance.LobbyId,
                ["Phase"] = m?.Phase.ToString(),
                ["Players"] = players
            };
        }

        /// <summary>Maç sonu flat paketi: MVP, first blood, son kill'ler, süre, kazanan.</summary>
        public static object BuildFinal(MatchDirector dir, StatsMissionBehavior behavior,
            MatchRecord combined, string winnerTeam, string reason)
        {
            var m = dir.M;
            var rows = CombinedRows(dir, behavior, combined);
            var players = MapEntries(dir, rows);

            var mvp = players.OrderByDescending(p => p.Score).FirstOrDefault();
            var feed = behavior?.KillFeed?.ToList() ?? new List<string>();

            var dur = combined != null ? combined.DurationSeconds
                    : (DateTime.UtcNow - (m?.StartedUtc ?? DateTime.UtcNow)).TotalSeconds;

            return new Dictionary<string, object>
            {
                ["GameId"] = m?.GameId,
                ["WinnerTeam"] = winnerTeam,                  // "A" | "B" — botta otomatik sonuç bunu okur
                ["Map"] = m?.Map ?? combined?.Map ?? "?",
                ["GameType"] = "Skirmish",
                ["Duration"] = FormatDuration(dur),
                ["AttackerScore"] = m?.ScoreA ?? 0,
                ["DefenderScore"] = m?.ScoreB ?? 0,
                ["CultureTeam1"] = m?.CultureA,
                ["CultureTeam2"] = m?.CultureB,
                ["MvpName"] = mvp?.Name,
                ["MvpScore"] = mvp?.Score ?? 0,
                ["FirstBlood"] = behavior?.FirstBlood,
                ["RecentKills"] = feed.Select(f => new Dictionary<string, object> { ["Killer"] = f, ["Victim"] = "" }).ToList(),
                ["LobbyName"] = FlorenceConfig.Instance.LobbyName,
                ["LobbyId"] = FlorenceConfig.Instance.LobbyId,
                ["Reason"] = reason,
                ["Players"] = players
            };
        }

        /// <summary>Faz kayıtlarını + aktif mission verisini tek MatchRecord'da birleştirir.</summary>
        public static MatchRecord BuildCombinedRecord(MatchDirector dir,
            StatsMissionBehavior behavior, List<MatchRecord> phaseRecords)
        {
            var m = dir.M;
            var all = new List<MatchRecord>(phaseRecords ?? new List<MatchRecord>());
            var liveRecord = behavior?.SnapshotRecord();
            if (liveRecord != null) all.Add(liveRecord);

            var combined = new MatchRecord
            {
                MatchId = (m?.GameId ?? 0) > 0 ? ("game_" + m.GameId) : DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"),
                ServerName = FlorenceConfig.Instance.LobbyName,
                Map = m?.Map ?? all.FirstOrDefault()?.Map ?? "?",
                GameType = "Skirmish",
                StartUtc = m?.StartedUtc ?? all.FirstOrDefault()?.StartUtc ?? DateTime.UtcNow,
                EndUtc = DateTime.UtcNow
            };
            combined.DurationSeconds = (combined.EndUtc - combined.StartUtc).TotalSeconds;

            int setOffset = 0;
            var byPid = new Dictionary<string, PlayerMatchEntry>();
            foreach (var rec in all)
            {
                foreach (var s in rec.Sets)
                {
                    s.Index += setOffset;
                    combined.Sets.Add(s);
                }
                foreach (var p in rec.Players)
                {
                    if (!byPid.TryGetValue(p.PlayerId, out var e))
                    {
                        e = new PlayerMatchEntry { PlayerId = p.PlayerId, Username = p.Username };
                        byPid[p.PlayerId] = e;
                    }
                    foreach (var kv in p.Sets) e.Sets[kv.Key + setOffset] = kv.Value;
                    foreach (var kv in p.SideBySet) e.SideBySet[kv.Key + setOffset] = kv.Value;
                    foreach (var kv in p.CultureBySet) e.CultureBySet[kv.Key + setOffset] = kv.Value;
                    e.Total.Merge(p.Total);
                }
                setOffset += Math.Max(1, rec.Sets.Count);
            }
            combined.Players = byPid.Values.ToList();
            return combined;
        }

        // ---- yardımcılar ----

        private static List<FlatPlayer> MapRows(MatchDirector dir, List<StatsMissionBehavior.LiveRow> rows)
        {
            var list = new List<FlatPlayer>();
            foreach (var r in rows)
            {
                var roster = dir.FindByPlayerId(r.Pid);
                list.Add(new FlatPlayer
                {
                    Name = r.Name,
                    Team = roster?.Team ?? "?",
                    Kills = r.Kills, Deaths = r.Deaths, Assists = r.Assists,
                    TeamKills = r.TeamKills, DamageDealt = r.Damage,
                    Score = (long)Math.Round(r.Score), PingMs = r.Ping,
                    IsSpectator = roster == null
                });
            }
            return list.OrderByDescending(p => p.Score).ToList();
        }

        private static List<FlatPlayer> CombinedRows(MatchDirector dir,
            StatsMissionBehavior behavior, MatchRecord combined)
        {
            // combined.Players -> flat satırlar
            var res = new List<FlatPlayer>();
            foreach (var p in combined?.Players ?? new List<PlayerMatchEntry>())
            {
                var roster = dir.FindByPlayerId(p.PlayerId);
                var t = p.Total;
                res.Add(new FlatPlayer
                {
                    Name = p.Username,
                    Team = roster?.Team ?? "?",
                    Kills = t.Kills.Total,
                    Deaths = t.Deaths.Total + t.Suicides,
                    Assists = t.Assists,
                    TeamKills = t.Teamkills.Total,
                    DamageDealt = t.Damage.Total,
                    Score = (long)Math.Round(t.Score),
                    PingMs = 0,
                    IsSpectator = roster == null
                });
            }
            return res;
        }

        private static List<FlatPlayer> MapEntries(MatchDirector dir, List<FlatPlayer> rows)
            => rows.OrderByDescending(p => p.Score).ToList();

        private static int TotalRoundsPlayed(MatchDirector dir)
        {
            var m = dir.M;
            if (m == null) return 0;
            int perSet = FlorenceConfig.Instance.RoundsPerSet;
            switch (m.Phase)
            {
                case MatchDirector.Phase.Set1: return m.RoundsInPhase;
                case MatchDirector.Phase.Set2Pending: return perSet;
                case MatchDirector.Phase.Set2: return perSet + m.RoundsInPhase;
                case MatchDirector.Phase.GoldenPending:
                case MatchDirector.Phase.Golden: return perSet * 2 + m.RoundsInPhase;
                default: return 0;
            }
        }

        private static string PhaseCulture(MatchDirector dir, bool team1)
        {
            var m = dir.M;
            if (m == null) return "?";
            if (m.Phase == MatchDirector.Phase.Golden || m.Phase == MatchDirector.Phase.GoldenPending)
                return FlorenceConfig.Instance.GoldenCulture;
            bool swapped = m.Phase == MatchDirector.Phase.Set2 || m.Phase == MatchDirector.Phase.Set2Pending;
            if (team1) return swapped ? m.CultureB : m.CultureA;
            return swapped ? m.CultureA : m.CultureB;
        }

        private static string FormatDuration(double sec)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0, sec));
            return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
        }
    }
}
