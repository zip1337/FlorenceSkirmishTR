using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace FlorenceSkirmishTR
{
    /// <summary>
    /// Çıktılar:
    ///   Data/matches/match_YYYYMMDD_HHMMSS.json  -> matchhistory sayfası verisi
    ///   Data/players/&lt;playerId&gt;.json         -> profil sayfası verisi (kümülatif)
    /// Opsiyonel: config'te BotPostUrl doluysa maç JSON'u oraya POST edilir.
    /// POST asla oyun thread'ini bloklamaz.
    /// </summary>
    public static class JsonStore
    {
        private static string MatchesDir => Path.Combine(FlorenceConfig.DataDir, "matches");
        private static string PlayersDir => Path.Combine(FlorenceConfig.DataDir, "players");

        public static void SaveMatch(MatchRecord record)
        {
            try
            {
                Directory.CreateDirectory(MatchesDir);
                var path = Path.Combine(MatchesDir, "match_" + record.MatchId + ".json");
                File.WriteAllText(path, JsonConvert.SerializeObject(record, Formatting.Indented));
                FLog.Info("Maç JSON yazıldı: " + path);
            }
            catch (Exception e)
            {
                FLog.Warn("Maç JSON yazılamadı: " + e.Message);
            }
        }

        public static void MergeAggregates(MatchRecord record,
            Dictionary<string, Dictionary<string, long>> killMatrix,
            Dictionary<string, string> names,
            List<Tuple<string, string, bool>> factionSetResults)
        {
            try
            {
                Directory.CreateDirectory(PlayersDir);

                // Ölüm matrisi = kill matrisinin tersi
                var deathMatrix = new Dictionary<string, Dictionary<string, long>>();
                foreach (var killer in killMatrix)
                    foreach (var victim in killer.Value)
                    {
                        if (!deathMatrix.TryGetValue(victim.Key, out var row))
                            deathMatrix[victim.Key] = row = new Dictionary<string, long>();
                        row.TryGetValue(killer.Key, out var c);
                        row[killer.Key] = c + victim.Value;
                    }

                foreach (var entry in record.Players)
                {
                    var agg = LoadAggregate(entry.PlayerId);
                    agg.LastUsername = entry.Username;
                    agg.MatchesPlayed++;
                    agg.Career.Merge(entry.Total);

                    // Nemesis / victims
                    if (killMatrix.TryGetValue(entry.PlayerId, out var killed))
                        foreach (var kv in killed)
                            Bump(agg.Killed, kv.Key, names, kv.Value);
                    if (deathMatrix.TryGetValue(entry.PlayerId, out var killedBy))
                        foreach (var kv in killedBy)
                            Bump(agg.KilledBy, kv.Key, names, kv.Value);

                    agg.LastUpdatedUtc = DateTime.UtcNow;
                    SaveAggregate(agg);
                }

                // Kültür bazlı set W/L
                foreach (var r in factionSetResults)
                {
                    var agg = LoadAggregate(r.Item1);
                    var cul = (r.Item2 ?? "").ToLowerInvariant();
                    if (string.IsNullOrEmpty(cul)) continue;
                    if (!agg.FactionSets.TryGetValue(cul, out var wl))
                        agg.FactionSets[cul] = wl = new long[2];
                    if (r.Item3) wl[0]++; else wl[1]++;
                    SaveAggregate(agg);
                }

                FLog.Info("Oyuncu profilleri güncellendi: " + record.Players.Count);
            }
            catch (Exception e)
            {
                FLog.Warn("Profil birleştirme hatası: " + e.Message);
            }
        }

        private static void Bump(Dictionary<string, NamedCount> dict, string pid,
            Dictionary<string, string> names, long amount)
        {
            if (!dict.TryGetValue(pid, out var nc))
                dict[pid] = nc = new NamedCount { Name = pid, Count = 0 };
            if (names.TryGetValue(pid, out var n)) nc.Name = n;
            nc.Count += amount;
        }

        private static PlayerAggregate LoadAggregate(string pid)
        {
            var path = AggregatePath(pid);
            try
            {
                if (File.Exists(path))
                {
                    var agg = JsonConvert.DeserializeObject<PlayerAggregate>(File.ReadAllText(path));
                    if (agg != null) return agg;
                }
            }
            catch (Exception e) { FLog.Warn("Profil okunamadı (" + pid + "): " + e.Message); }
            return new PlayerAggregate { PlayerId = pid };
        }

        private static void SaveAggregate(PlayerAggregate agg)
        {
            try
            {
                File.WriteAllText(AggregatePath(agg.PlayerId),
                    JsonConvert.SerializeObject(agg, Formatting.Indented));
            }
            catch (Exception e) { FLog.Warn("Profil yazılamadı (" + agg.PlayerId + "): " + e.Message); }
        }

        private static string AggregatePath(string pid)
        {
            var safe = new string(pid.Where(c => char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_').ToArray());
            return Path.Combine(PlayersDir, safe + ".json");
        }

    }
}
