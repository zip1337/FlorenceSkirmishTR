using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlorenceSkirmishTR
{
    /// <summary>
    /// Bot ile iki yönlü köprü.
    /// GELEN (listener, sadece 127.0.0.1):
    ///   GET  /health      -> faz/skor/gameId
    ///   POST /match       -> roster kilidi (Bearer token)
    ///   POST /match/end   -> zorla bitir (Bearer token)
    /// GİDEN (fire-and-forget, timeout'lu — oyun thread'i ASLA beklemez):
    ///   POST {bot}/link, {bot}/stats, {bot}/match-result
    /// </summary>
    public static class BotLink
    {
        private static HttpListener _listener;
        private static readonly HttpClient _http = new HttpClient();

        public static void Start()
        {
            var cfg = FlorenceConfig.Instance;
            var prefix = $"http://127.0.0.1:{cfg.ListenPort}/";
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add(prefix);
                _listener.Start();
                Task.Run(AcceptLoop);
                FLog.Info($"Bot köprüsü dinliyor: {prefix}  (lobby={cfg.LobbyId})");
                if (string.IsNullOrEmpty(cfg.BotToken))
                    FLog.Warn("BotToken BOŞ: bu makinedeki her program maç başlatıp bitirebilir. fsk_config.json içinde BotToken belirle.");
            }
            catch (Exception e)
            {
                FLog.Warn($"Listener başlatılamadı ({prefix}): {e.Message} — FSK_PORT env değişkenini ve port çakışmasını kontrol et.");
            }
        }

        public static void Stop()
        {
            try { _listener?.Stop(); } catch { }
        }

        private static async Task AcceptLoop()
        {
            while (_listener != null && _listener.IsListening)
            {
                HttpListenerContext ctx = null;
                try { ctx = await _listener.GetContextAsync().ConfigureAwait(false); }
                catch { break; }
                _ = Task.Run(() => Handle(ctx));
            }
        }

        private static void Handle(HttpListenerContext ctx)
        {
            string responseJson;
            int status = 200;
            try
            {
                var path = ctx.Request.Url?.AbsolutePath ?? "/";
                var method = ctx.Request.HttpMethod;

                if (method == "GET" && (path == "/health" || path == "/"))
                {
                    responseJson = MatchDirector.Instance.HealthJson();
                }
                else if (method == "POST" && !CheckAuth(ctx.Request))
                {
                    status = 401;
                    responseJson = "{\"ok\":false,\"error\":\"unauthorized\"}";
                }
                else if (method == "POST" && path == "/match")
                {
                    var body = ReadBody(ctx.Request);
                    responseJson = MatchDirector.Instance.LoadRoster(JObject.Parse(body));
                }
                else if (method == "POST" && path == "/match/end")
                {
                    responseJson = MatchDirector.Instance.ForceEnd("bot /match/end");
                }
                else
                {
                    status = 404;
                    responseJson = "{\"ok\":false,\"error\":\"not_found\"}";
                }
            }
            catch (Exception e)
            {
                status = 500;
                responseJson = JsonConvert.SerializeObject(new { ok = false, error = e.Message });
                FLog.Warn("Listener handler: " + e.Message);
            }

            try
            {
                var bytes = Encoding.UTF8.GetBytes(responseJson);
                ctx.Response.StatusCode = status;
                ctx.Response.ContentType = "application/json";
                ctx.Response.ContentLength64 = bytes.Length;
                ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                ctx.Response.Close();
            }
            catch { }
        }

        private static bool CheckAuth(HttpListenerRequest req)
        {
            var token = FlorenceConfig.Instance.BotToken;
            if (string.IsNullOrEmpty(token)) return true;
            var auth = req.Headers["Authorization"] ?? "";
            var got = auth.StartsWith("Bearer ") ? auth.Substring(7) : (req.Headers["x-florence-token"] ?? "");
            return got == token;
        }

        private static string ReadBody(HttpListenerRequest req)
        {
            using (var sr = new StreamReader(req.InputStream, req.ContentEncoding ?? Encoding.UTF8))
                return sr.ReadToEnd();
        }

        // ================= GİDEN =================

        public static void PostLink(string discordId, string playerId, string displayName, long gameId, string lobbyId)
        {
            FirePost("/link", new { discordId, playerId, displayName, gameId, lobbyId });
        }

        public static void PostLiveStats(object flatStats)
        {
            var cfg = FlorenceConfig.Instance;
            FirePost("/stats", new { lobbyId = cfg.LobbyId, lobbyName = cfg.LobbyName, stats = flatStats });
        }

        public static void PostMatchResult(object flatStats, MatchRecord record, string reason)
        {
            var cfg = FlorenceConfig.Instance;
            FirePost("/match-result", new
            {
                lobbyId = cfg.LobbyId,
                lobbyName = cfg.LobbyName,
                stats = flatStats,
                record,
                reason
            });
        }

        private static void FirePost(string path, object body)
        {
            var cfg = FlorenceConfig.Instance;
            var url = cfg.BotBaseUrl.TrimEnd('/') + path;
            var json = JsonConvert.SerializeObject(body);
            Task.Run(async () =>
            {
                try
                {
                    using (var cts = new CancellationTokenSource(cfg.BotPostTimeoutMs))
                    using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
                    {
                        if (!string.IsNullOrEmpty(cfg.BotToken))
                            content.Headers.TryAddWithoutValidation("x-florence-token", cfg.BotToken);
                        var resp = await _http.PostAsync(url, content, cts.Token).ConfigureAwait(false);
                        FLog.Verbose($"POST {path} -> {(int)resp.StatusCode}");
                    }
                }
                catch (Exception e)
                {
                    FLog.Verbose($"POST {path} başarısız: {e.Message}");
                }
            });
        }
    }
}
