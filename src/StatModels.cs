using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace FlorenceSkirmishTR
{
    /// <summary>Vuruş kategorileri — bannerlord.gg'deki 6'lı kırılımın birebir karşılığı.</summary>
    public enum HitCategory
    {
        Melee,
        Ranged,          // yay / arbalet
        Throwing,
        MountedMelee,
        MountedRanged,
        MountedThrowing
    }

    /// <summary>6 kategorili sayaç seti (kill, ölüm, hasar, tk... hepsi bunu kullanır).</summary>
    public class CategoryCounter
    {
        public long Melee { get; set; }
        public long Ranged { get; set; }
        public long Throwing { get; set; }
        public long MountedMelee { get; set; }
        public long MountedRanged { get; set; }
        public long MountedThrowing { get; set; }

        [JsonIgnore]
        public long Total => Melee + Ranged + Throwing + MountedMelee + MountedRanged + MountedThrowing;

        public void Add(HitCategory cat, long amount = 1)
        {
            switch (cat)
            {
                case HitCategory.Melee: Melee += amount; break;
                case HitCategory.Ranged: Ranged += amount; break;
                case HitCategory.Throwing: Throwing += amount; break;
                case HitCategory.MountedMelee: MountedMelee += amount; break;
                case HitCategory.MountedRanged: MountedRanged += amount; break;
                case HitCategory.MountedThrowing: MountedThrowing += amount; break;
            }
        }

        public void Merge(CategoryCounter o)
        {
            Melee += o.Melee; Ranged += o.Ranged; Throwing += o.Throwing;
            MountedMelee += o.MountedMelee; MountedRanged += o.MountedRanged; MountedThrowing += o.MountedThrowing;
        }
    }

    /// <summary>
    /// Bir oyuncunun bir "segment" (set / maç toplamı / kariyer) içindeki tüm istatistikleri.
    /// bannerlord.gg profil sayfasındaki her satırın karşılığı burada var.
    /// </summary>
    public class PlayerSegmentStats
    {
        // Kills / Deaths / Assists
        public CategoryCounter Kills { get; set; } = new CategoryCounter();
        public CategoryCounter Deaths { get; set; } = new CategoryCounter();
        public long Assists { get; set; }
        public long Suicides { get; set; }
        [JsonIgnore] public long TotalKills => Kills.Total;
        [JsonIgnore] public long TotalDeaths => Deaths.Total; // tk hariç

        // Damage
        public CategoryCounter Damage { get; set; } = new CategoryCounter();
        public long EnemyHorseDamage { get; set; }

        // Friendly fire — verilen
        public CategoryCounter TeamDamage { get; set; } = new CategoryCounter();
        public long FriendlyHorseDamage { get; set; }
        public CategoryCounter Teamkills { get; set; } = new CategoryCounter();

        // Friendly fire — alınan
        public CategoryCounter TeamDamageReceived { get; set; } = new CategoryCounter();
        public long FriendlyHorseDamageReceived { get; set; }
        public CategoryCounter DeathsByTeammates { get; set; } = new CategoryCounter();

        // Menzilli isabet (AB = arrow/bolt, T = throwing)
        public long ShotsAB { get; set; }
        public long HitsAB { get; set; }
        public long ShieldHitsAB { get; set; }
        public long HeadshotsAB { get; set; }
        public long ShotsT { get; set; }
        public long HitsT { get; set; }
        public long ShieldHitsT { get; set; }
        public long HeadshotsT { get; set; }

        // Özel istatistikler
        public long HitKicks { get; set; }
        public long OneHits { get; set; }
        public long GotOneHit { get; set; }
        public long ChainKills { get; set; }
        public long HorseBumpKills { get; set; }
        public long CouchedKills { get; set; }
        public long ShotOffLedge { get; set; }
        public long ThrewOffLedge { get; set; }
        public long KickedOffLedge { get; set; }
        public long HitOffLedge { get; set; }

        // Yaşam süresi / spawn
        public double LifespanSeconds { get; set; }
        public long SpawnCount { get; set; }

        // Round sayacı: oynanan - kazanılan | berabere | kaybedilen
        public long RoundsPlayed { get; set; }
        public long RoundsWon { get; set; }
        public long RoundsDraw { get; set; }
        public long RoundsLost { get; set; }

        // Kill participation: (kill + assist alınan düşman ölümleri) / segmentteki toplam düşman ölümü
        public long ParticipatedEnemyDeaths { get; set; }
        public long EnemyDeathsInSegment { get; set; }

        public double Score { get; set; }

        public void Merge(PlayerSegmentStats o)
        {
            Kills.Merge(o.Kills); Deaths.Merge(o.Deaths);
            Assists += o.Assists; Suicides += o.Suicides;
            Damage.Merge(o.Damage); EnemyHorseDamage += o.EnemyHorseDamage;
            TeamDamage.Merge(o.TeamDamage); FriendlyHorseDamage += o.FriendlyHorseDamage;
            Teamkills.Merge(o.Teamkills);
            TeamDamageReceived.Merge(o.TeamDamageReceived);
            FriendlyHorseDamageReceived += o.FriendlyHorseDamageReceived;
            DeathsByTeammates.Merge(o.DeathsByTeammates);
            ShotsAB += o.ShotsAB; HitsAB += o.HitsAB; ShieldHitsAB += o.ShieldHitsAB; HeadshotsAB += o.HeadshotsAB;
            ShotsT += o.ShotsT; HitsT += o.HitsT; ShieldHitsT += o.ShieldHitsT; HeadshotsT += o.HeadshotsT;
            HitKicks += o.HitKicks; OneHits += o.OneHits; GotOneHit += o.GotOneHit;
            ChainKills += o.ChainKills; HorseBumpKills += o.HorseBumpKills; CouchedKills += o.CouchedKills;
            ShotOffLedge += o.ShotOffLedge; ThrewOffLedge += o.ThrewOffLedge;
            KickedOffLedge += o.KickedOffLedge; HitOffLedge += o.HitOffLedge;
            LifespanSeconds += o.LifespanSeconds; SpawnCount += o.SpawnCount;
            RoundsPlayed += o.RoundsPlayed; RoundsWon += o.RoundsWon;
            RoundsDraw += o.RoundsDraw; RoundsLost += o.RoundsLost;
            ParticipatedEnemyDeaths += o.ParticipatedEnemyDeaths;
            EnemyDeathsInSegment += o.EnemyDeathsInSegment;
            Score += o.Score;
        }
    }

    /// <summary>Maç kaydında bir oyuncunun set bazlı görünümü.</summary>
    public class PlayerMatchEntry
    {
        public string PlayerId { get; set; }
        public string Username { get; set; }
        /// <summary>Set index -> hangi taraf (Attacker/Defender) + kültür.</summary>
        public Dictionary<int, string> SideBySet { get; set; } = new Dictionary<int, string>();
        public Dictionary<int, string> CultureBySet { get; set; } = new Dictionary<int, string>();
        public Dictionary<int, PlayerSegmentStats> Sets { get; set; } = new Dictionary<int, PlayerSegmentStats>();
        public PlayerSegmentStats Total { get; set; } = new PlayerSegmentStats();
    }

    public class RoundRecord
    {
        public int Index { get; set; }
        public string WinnerSide { get; set; } // Attacker / Defender / None
        public double DurationSeconds { get; set; }
    }

    public class SetRecord
    {
        public int Index { get; set; }
        public string AttackerCulture { get; set; }
        public string DefenderCulture { get; set; }
        public int AttackerRoundWins { get; set; }
        public int DefenderRoundWins { get; set; }
        public int Draws { get; set; }
        public List<RoundRecord> Rounds { get; set; } = new List<RoundRecord>();
    }

    /// <summary>Maç sonunda diske / bota giden ana kayıt — matchhistory sayfasının verisi.</summary>
    public class MatchRecord
    {
        public string MatchId { get; set; }
        public string ServerName { get; set; }
        public string Map { get; set; }
        public string GameType { get; set; }
        public DateTime StartUtc { get; set; }
        public DateTime EndUtc { get; set; }
        public double DurationSeconds { get; set; }
        public List<SetRecord> Sets { get; set; } = new List<SetRecord>();
        public List<PlayerMatchEntry> Players { get; set; } = new List<PlayerMatchEntry>();
    }

    /// <summary>Data/players/&lt;id&gt;.json — profil sayfasının kümülatif verisi.</summary>
    public class PlayerAggregate
    {
        public string PlayerId { get; set; }
        public string LastUsername { get; set; }
        public long MatchesPlayed { get; set; }
        public PlayerSegmentStats Career { get; set; } = new PlayerSegmentStats();

        /// <summary>Kültür bazlı set kazanma: culture -> [won, lost].</summary>
        public Dictionary<string, long[]> FactionSets { get; set; } = new Dictionary<string, long[]>();

        /// <summary>Nemesis: beni öldürenler. playerId -> {name, count}.</summary>
        public Dictionary<string, NamedCount> KilledBy { get; set; } = new Dictionary<string, NamedCount>();
        /// <summary>Victims: benim öldürdüklerim.</summary>
        public Dictionary<string, NamedCount> Killed { get; set; } = new Dictionary<string, NamedCount>();

        public DateTime LastUpdatedUtc { get; set; }
    }

    public class NamedCount
    {
        public string Name { get; set; }
        public long Count { get; set; }
    }
}
