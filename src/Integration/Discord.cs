using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace Blot
{
    // Every rite and blessing is announced on Discord (docs/10-discord.md). ServerGuard's
    // webhooks when ServerGuard 2.2 is loaded, Blót's own otherwise. Fire and forget on a
    // worker thread; a failure is logged, never retried.
    internal static class Discord
    {
        public static void Public(string text) => Post("public", text);
        public static void Admin(string text) => Post("admin", text);

        public static void Post(string channel, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (text.Length > 1900) text = text.Substring(0, 1900) + "...";
            BlotPlugin.Log.LogInfo($"[discord:{channel}] {text}");

            if (BlotConfig.PreferServerGuard.Value && ServerGuardBridge.PostDiscord(channel, text)) return;

            var url = channel == "admin" && !string.IsNullOrWhiteSpace(BlotConfig.DiscordWebhookUrlAdmin.Value)
                ? BlotConfig.DiscordWebhookUrlAdmin.Value
                : BlotConfig.DiscordWebhookUrl.Value;
            if (string.IsNullOrWhiteSpace(url)) return;

            var body = "{\"content\":" + JsonString(text) + "}";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url.Trim());
                    req.Method = "POST";
                    req.ContentType = "application/json";
                    req.Timeout = 10000;
                    var bytes = Encoding.UTF8.GetBytes(body);
                    using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
                    using (var resp = (HttpWebResponse)req.GetResponse()) { }
                }
                catch (Exception ex)
                {
                    BlotPlugin.Log.LogWarning($"Discord post failed: {ex.Message}");
                }
            });
        }

        private static string JsonString(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
