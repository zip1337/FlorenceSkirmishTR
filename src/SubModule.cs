using System;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace FlorenceSkirmishTR
{
    public class FlorenceSubModule : MBSubModuleBase
    {
        private static StatsMissionBehavior _current;
        private static bool _started;

        // OnSubModuleLoad MUTLAKA hafif ve exception-suz olmali:
        // burada patlarsa oyun modu SESSIZCE atar (Server DLL'ine bakma satiri bile cikmaz).
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                Console.WriteLine("[FSK] " + FLog.Build + " yuklendi. " + FLog.Credit);
                TaleWorlds.Library.Debug.Print("[FSK] " + FLog.Build + " yuklendi.");
            }
            catch { }
        }

        // Agir isler (config okuma + HttpListener) burada: mod kesin yuklendikten sonra.
        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            EnsureStarted();
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            if (!_started) EnsureStarted();  // ekransiz dedicated'da guvenlik agi
        }

        private static void EnsureStarted()
        {
            if (_started) return;
            _started = true;
            try
            {
                var cfg = FlorenceConfig.Instance;
                FLog.Info("==========================================================");
                FLog.Info("  " + FLog.Build);
                FLog.Info("  " + FLog.Credit);
                FLog.Info($"  Lobby={cfg.LobbyId}  Port={cfg.ListenPort}  Bot={cfg.BotBaseUrl}");
                FLog.Info("==========================================================");
                BotLink.Start();
            }
            catch (Exception e)
            {
                try { Console.WriteLine("[FSK] EnsureStarted HATA: " + e); } catch { }
            }
        }

        protected override void OnSubModuleUnloaded()
        {
            try { BotLink.Stop(); } catch { }
            base.OnSubModuleUnloaded();
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (!GameNetwork.IsServer) return;

            _current = new StatsMissionBehavior();
            mission.AddMissionBehavior(_current);
            mission.AddMissionBehavior(new ChatBehavior());
        }

        // ---- Konsol komutları: fsk.* ----

        [CommandLineFunctionality.CommandLineArgumentFunction("status", "fsk")]
        public static string ConsoleStatus(List<string> args)
        {
            var d = MatchDirector.Instance;
            var head = _current != null ? _current.StatusText() : "aktif mission yok";
            var m = d.M;
            var match = m == null ? "MM maçı yok"
                : $"Game #{m.GameId} faz={m.Phase} skor {m.ScoreA}-{m.ScoreB} roster={m.Roster.Count}";
            return $"{FLog.Build} | {head} | {match}";
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("reload_config", "fsk")]
        public static string ConsoleReloadConfig(List<string> args)
        {
            FlorenceConfig.Reload();
            var c = FlorenceConfig.Instance;
            return $"Config yenilendi. Lobby={c.LobbyId} Port={c.ListenPort} Bot={c.BotBaseUrl}";
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("force_end", "fsk")]
        public static string ConsoleForceEnd(List<string> args)
        {
            return MatchDirector.Instance.ForceEnd("konsol fsk.force_end");
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("ab", "fsk")]
        public static string ConsoleAnnounce(List<string> args)
        {
            var text = args != null ? string.Join(" ", args) : "";
            if (string.IsNullOrWhiteSpace(text)) return "Kullanım: fsk.ab mesaj";
            Announcer.Broadcast(text);
            return "Duyuruldu.";
        }
    }
}
