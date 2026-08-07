using System;
using TaleWorlds.MountAndBlade;
// Tam adres sabitleme (alias): iki derleme turunda senin derleyicinin kanitladigi konumlar.
// Belirsizlik/ambiguity ihtimali sifir; yanlis cikan olursa TEK satir hata verir.
using ServerMessage = NetworkMessages.FromServer.ServerMessage;
using PlayerMessageAll = NetworkMessages.FromClient.PlayerMessageAll;
using PlayerMessageTeam = NetworkMessages.FromClient.PlayerMessageTeam;

namespace FlorenceSkirmishTR
{
    /// <summary>
    /// Sunucu duyuruları. Broadcast = herkese, Whisper = tek oyuncuya.
    /// ServerMessage native chat mesajı olarak istemcide görünür.
    /// </summary>
    public static class Announcer
    {
        public static void Broadcast(string text)
        {
            try
            {
                GameNetwork.BeginBroadcastModuleEvent();
                GameNetwork.WriteMessage(new ServerMessage(text, false));
                GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
            }
            catch (Exception e) { FLog.Verbose("Broadcast: " + e.Message); }
            FLog.Info("[AB] " + text);
        }

        public static void Whisper(NetworkCommunicator peer, string text)
        {
            if (peer == null) return;
            try
            {
                GameNetwork.BeginModuleEventAsServer(peer);
                GameNetwork.WriteMessage(new ServerMessage(text, false));
                GameNetwork.EndModuleEventAsServer();
            }
            catch (Exception e) { FLog.Verbose("Whisper: " + e.Message); }
        }
    }

    /// <summary>
    /// Oyuncu chat mesajlarını sunucu tarafında yakalar: !dogrula KOD / !verify KOD.
    /// MissionNetwork tabanlı — mesaj handler kaydı bu sınıf üzerinden yapılır.
    /// NOT: PlayerMessageAll/PlayerMessageTeam kayıt imzası TW sürümüne göre
    /// ufak oynayabilir; derleme hatası çıkarsa bu dosya tek başına düzeltilir.
    /// </summary>
    public class ChatBehavior : MissionNetwork
    {
        public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

        protected override void AddRemoveMessageHandlers(
            GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
        {
            base.AddRemoveMessageHandlers(registerer);
            if (GameNetwork.IsServer)
            {
                registerer.Register<PlayerMessageAll>(HandleAll);
                registerer.Register<PlayerMessageTeam>(HandleTeam);
            }
        }

        private bool HandleAll(NetworkCommunicator peer, PlayerMessageAll msg)
        {
            return HandleText(peer, msg.Message);
        }

        private bool HandleTeam(NetworkCommunicator peer, PlayerMessageTeam msg)
        {
            return HandleText(peer, msg.Message);
        }

        /// <summary>true dönerse mesaj işlendi (komutları chate düşürmemek için yutuyoruz).</summary>
        private bool HandleText(NetworkCommunicator peer, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var t = text.Trim();

            if (t.StartsWith("!dogrula ", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("!doğrula ", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("!verify ", StringComparison.OrdinalIgnoreCase))
            {
                var idx = t.IndexOf(' ');
                var code = idx > 0 ? t.Substring(idx + 1).Trim() : "";
                MatchDirector.Instance.TryVerify(peer, code);
                return true; // komutu chate basma
            }

            if (t.Equals("!skor", StringComparison.OrdinalIgnoreCase))
            {
                var m = MatchDirector.Instance.M;
                Announcer.Whisper(peer, m == null
                    ? "Aktif MM maçı yok."
                    : $"Game #{m.GameId} · {m.TeamNameA} {m.ScoreA} – {m.ScoreB} {m.TeamNameB} · Faz: {m.Phase}");
                return true;
            }

            return false;
        }
    }
}
