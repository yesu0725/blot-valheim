using System;
using System.Reflection;

namespace Blot
{
    // ServerGuard's public API, bound by reflection so Blót loads without it
    // (docs/11-serverguard-integration.md). Every call is wrapped: a missing or older
    // ServerGuard just means "not available". Blót uses it for Discord and staff checks.
    internal static class ServerGuardBridge
    {
        private static bool _probed;
        private static Type _api;
        private static PropertyInfo _progressionActive;
        private static MethodInfo _postDiscord, _isStaff;

        public static bool Present
        {
            get { Probe(); return _api != null; }
        }

        // Shown in `blot status` only.
        public static bool ProgressionActive
        {
            get
            {
                Probe();
                try { return _progressionActive != null && (bool)_progressionActive.GetValue(null, null); }
                catch { return false; }
            }
        }

        private static void Probe()
        {
            if (_probed) return;
            _probed = true;
            try
            {
                _api = Type.GetType("ValheimServerGuard.ServerGuardApi, Valheim-ServerGuard");
                if (_api == null) return;
                var ver = _api.GetField("ApiVersion");
                if (ver == null || (int)ver.GetValue(null) < 1) { _api = null; return; }
                _progressionActive = _api.GetProperty("ProgressionActive");
                _postDiscord = _api.GetMethod("PostDiscord");
                _isStaff = _api.GetMethod("IsStaff");          // 2.2.0+, may be missing
                BlotPlugin.Log.LogInfo("ServerGuard API found: Discord posts and staff checks go through ServerGuard.");
            }
            catch (Exception ex)
            {
                BlotPlugin.Log.LogWarning($"ServerGuard API probe failed: {ex.Message}");
                _api = null;
            }
        }

        public static bool PostDiscord(string channel, string message)
        {
            Probe();
            try { return _postDiscord != null && (bool)_postDiscord.Invoke(null, new object[] { channel, message }); }
            catch { return false; }
        }

        public static bool IsStaff(string steamId)
        {
            Probe();
            try { return _isStaff != null && (bool)_isStaff.Invoke(null, new object[] { steamId }); }
            catch { return false; }
        }
    }
}
