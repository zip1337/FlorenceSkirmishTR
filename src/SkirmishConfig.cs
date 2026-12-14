using System;
using System.IO;
using Newtonsoft.Json;

namespace PublicSkirmish
{
    /// <summary>
    /// Tek config: Modules/PublicSkirmish/fsk_config.json (ilk çalışmada oluşur).
    /// Instance-özel değerler ENV'den override edilir:
    ///   FSK_PORT       -> ListenPort   (lobi başına farklı olmak ZORUNDA)
    ///   FSK_LOBBY      -> LobbyId      (silent / echo / iron / ember / frost)
    ///   FSK_LOBBY_NAME -> LobbyName
    /// </summary>
    public class SkirmishConfig
    {
        // ---- Bot bağlantısı ----
        public string BotBaseUrl { get; set; } = "http://127.0.0.1:8799";
        public string BotToken { get; set; } = "";
        public int BotPostTimeoutMs { get; set; } = 4000;

        // ---- Bu instance ----
        public string LobbyId { get; set; } = "silent";
        public string LobbyName { get; set; } = "FLRC Skirmish Silent";
        public int ListenPort { get; set; } = 8787;

        // ---- Maç formatı ----
        public int RoundsPerSet { get; set; } = 3;          // 3 round + swap + 3 round
        public string GoldenCulture { get; set; } = "vlandia";
        public int LiveIntervalSeconds { get; set; } = 12;

        // ---- İstatistik ayarları ----
        public float AssistWindowSeconds { get; set; } = 10f;
        public float MinAssistDamage { get; set; } = 25f;
        public float ChainKillWindowSeconds { get; set; } = 1.8f;
        public float LedgeAttributionSeconds { get; set; } = 5f;
        public float CouchDamageThreshold { get; set; } = 90f;
        public float ScoreDamageWeight { get; set; } = 1.0f;
        public float ScoreKillWeight { get; set; } = 20f;
        public float ScoreAssistWeight { get; set; } = 10f;
        public bool VerboseLog { get; set; } = false;

        private static SkirmishConfig _instance;
        public static SkirmishConfig Instance => _instance ?? (_instance = Load());

        public static string ModuleRoot
        {
            get
            {
                try { return TaleWorlds.ModuleManager.ModuleHelper.GetModuleFullPath("PublicSkirmish"); }
                catch { return AppDomain.CurrentDomain.BaseDirectory; }
            }
        }

        public static string ConfigPath => Path.Combine(ModuleRoot, "fsk_config.json");
        public static string DataDir => Path.Combine(ModuleRoot, "Data");

        private static SkirmishConfig Load()
        {
            try
            {
                if (LegacyData.Import(ModuleRoot))
                    FLog.Info("Ayarlar ve istatistikler eski " + LegacyData.OldModuleId + " klasöründen kopyalandı.");
            }
            catch (Exception e) { FLog.Warn("Eski modül verisi kopyalanamadı: " + e.Message); }

            SkirmishConfig cfg = null;
            try
            {
                if (File.Exists(ConfigPath))
                    cfg = JsonConvert.DeserializeObject<SkirmishConfig>(File.ReadAllText(ConfigPath));
            }
            catch (Exception e) { FLog.Warn("Config okunamadı: " + e.Message); }

            if (cfg == null)
            {
                cfg = new SkirmishConfig();
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                    File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(cfg, Formatting.Indented));
                }
                catch { }
            }

            // ENV override — aynı Modules klasörünü paylaşan iki instance için tek yol
            var p = Environment.GetEnvironmentVariable("FSK_PORT");
            if (int.TryParse(p, out var port)) cfg.ListenPort = port;
            var l = Environment.GetEnvironmentVariable("FSK_LOBBY");
            if (!string.IsNullOrWhiteSpace(l)) cfg.LobbyId = l.Trim();
            var ln = Environment.GetEnvironmentVariable("FSK_LOBBY_NAME");
            if (!string.IsNullOrWhiteSpace(ln)) cfg.LobbyName = ln.Trim();

            return cfg;
        }

        public static void Reload() { _instance = null; }
    }

    public static class FLog
    {
        public const string Build = "PublicSkirmish v4.0.0";
        public const string Credit = "zip1337 tarafından özenle hazırlandı";

        public static void Info(string msg)
        {
            var line = "[FSK] " + msg;
            Console.WriteLine(line);
            TaleWorlds.Library.Debug.Print(line);
        }

        public static void Warn(string msg) => Info("UYARI: " + msg);

        public static void Verbose(string msg)
        {
            if (SkirmishConfig.Instance.VerboseLog) Info(msg);
        }
    }
}
