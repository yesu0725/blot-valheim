using System;
using System.Globalization;
using System.Linq;

namespace Blot
{
    // Blessings (docs/03-blessings.md): a world modifier boosted for a while. The server
    // sets the key directly (ServerSetKey: GlobalKeyAdd + SendGlobalKeys), remembers
    // the admin's original value, and restores it when the timer runs out. Timers count
    // only while someone is online. GlobalKeyAdd also writes the world's starting keys,
    // so the original is restored on every boot unless the blessing is still running
    // (invariant 10).
    internal static partial class BlotServer
    {
        private static void CheckMilestones(int before, int after)
        {
            int every = Math.Max(1, BlotConfig.MilestoneEvery.Value);
            int reached = after / every;
            while (State.MilestonesGranted < reached)
            {
                State.MilestonesGranted++;
                var def = MilestoneBlessing(State.MilestonesGranted);
                if (def != null) StartBlessing(def, def.Minutes, $"milestone {State.MilestonesGranted * every}");
            }
        }

        public static BlessingDef MilestoneBlessing(int milestone)
        {
            var order = Tables.Blessings.MilestoneOrder;
            if (order == null || order.Count == 0) return null;
            var id = order[(milestone - 1) % order.Count];
            if (id == "@random")
            {
                var pool = Tables.Blessings.RandomPool.Select(Tables.FindBlessing).Where(b => b != null).ToList();
                if (pool.Count == 0) return null;
                return pool[UnityEngine.Random.Range(0, pool.Count)];
            }
            return Tables.FindBlessing(id);
        }

        // Same blessing again adds time; it never multiplies twice.
        public static string StartBlessing(BlessingDef def, float minutes, string why)
        {
            if (ZoneSystem.instance == null) return "The world is not ready.";
            if (!TryParseKey(def.Key, out var gk)) return $"`{def.Key}` is not a world modifier.";
            var key = gk.ToString().ToLowerInvariant();

            var running = State.Blessings.FirstOrDefault(b => b.Key == key);
            if (running != null)
            {
                if (running.Id != def.Id)
                    return $"Another blessing ({running.Id}) already holds {gk}.";
                running.SecondsLeft += minutes * 60.0;
                AnnounceBlessingStart(def, running.SecondsLeft, why, extended: true);
                MarkDirty(state: true);
                return $"{def.Name} extended to {Format(running.SecondsLeft)}.";
            }

            var b = new ActiveBlessing { Id = def.Id, Key = key, SecondsLeft = minutes * 60.0 };
            if (ZoneSystem.instance.GetGlobalKey(gk, out string value)) { b.HadOriginal = true; b.Original = value ?? ""; }

            if (def.Multiplier > 0f)
            {
                float baseValue = 100f;
                if (b.HadOriginal && float.TryParse(b.Original, NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) baseValue = v;
                ServerSetKey(gk + " " + Math.Round(baseValue * def.Multiplier, 1).ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                if (b.HadOriginal) return $"{gk} is already on in this world - nothing to bless.";
                ServerSetKey(gk.ToString());
            }

            State.Blessings.Add(b);
            AddLog($"blessing {def.Id} started ({why})");
            AnnounceBlessingStart(def, b.SecondsLeft, why, extended: false);
            MarkDirty(state: true);
            return $"{def.Name} started for {Format(b.SecondsLeft)}.";
        }

        public static string EndBlessing(string idOrKey, string why)
        {
            var b = State.Blessings.FirstOrDefault(x => x.Id == idOrKey || x.Key == idOrKey);
            if (b == null)
            {
                var def0 = Tables.FindBlessing(idOrKey);
                if (def0 != null) b = State.Blessings.FirstOrDefault(x => x.Id == def0.Id);
            }
            if (b == null) return $"No blessing `{idOrKey}` is running.";
            Restore(b);
            State.Blessings.Remove(b);
            var def = Tables.FindBlessing(b.Id);
            var name = def != null ? def.Name : b.Id;
            AddLog($"blessing {b.Id} ended ({why})");
            Announce($"Blot Blessing - {name} has faded.");
            Discord.Public($":hourglass: **{name}** has faded.");
            MarkDirty(state: true);
            return $"{name} ended.";
        }

        private static void Restore(ActiveBlessing b)
        {
            if (ZoneSystem.instance == null || !TryParseKey(b.Key, out var gk)) return;
            if (b.HadOriginal)
            {
                if (b.Original.Length > 0) ServerSetKey($"{gk} {b.Original}");
                else ServerSetKey(gk.ToString());
            }
            else ServerRemoveKey(gk.ToString());
        }

        private static void TickBlessings(double secs)
        {
            if (State.Blessings.Count == 0) return;
            if (BlotConfig.OnlineOnlyTimers.Value && Accounts.Online().Count == 0) return;
            foreach (var b in State.Blessings.ToList())
            {
                b.SecondsLeft -= secs;
                if (b.SecondsLeft <= 0) EndBlessing(b.Id, "time");
            }
            _dirty = true;
        }

        // A crash mid-blessing must not make it permanent: re-apply running ones (the world
        // file may already hold the boosted value) and restore the rest.
        private static void RestoreBlessingsAtBoot()
        {
            foreach (var b in State.Blessings.ToList())
            {
                if (b.SecondsLeft <= 0) { Restore(b); State.Blessings.Remove(b); continue; }
                var def = Tables.FindBlessing(b.Id);
                if (def == null || !TryParseKey(b.Key, out var gk)) { Restore(b); State.Blessings.Remove(b); continue; }
                if (def.Multiplier > 0f)
                {
                    float baseValue = 100f;
                    if (b.HadOriginal && float.TryParse(b.Original, NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) baseValue = v;
                    ServerSetKey(gk + " " + Math.Round(baseValue * def.Multiplier, 1).ToString(CultureInfo.InvariantCulture));
                }
                else ServerSetKey(gk.ToString());
            }
        }

        // 0.2.x let Ragnarok's finishers pick a permanent blessing and the combat difficulty.
        // Both wrote world modifiers that GlobalKeyAdd also saves as the world's starting keys,
        // so a world that ran 0.2.x gets its own values back once, here.
        private static readonly string[] CombatKeys = { "playerdamage", "enemydamage", "enemyspeedsize", "enemyleveluprate" };

        private static void RollBackLegacyRewards()
        {
            if (ZoneSystem.instance == null) return;
            if (State.Permanent != null)
            {
                Restore(State.Permanent);
                AddLog($"0.2.x permanent blessing {State.Permanent.Id} rolled back");
                BlotPlugin.Log.LogInfo($"Rolled back the 0.2.x permanent blessing {State.Permanent.Id}.");
                State.Permanent = null;
            }
            if (!string.IsNullOrEmpty(State.Difficulty) || State.DifficultyOriginal != null)
            {
                foreach (var k in CombatKeys) ServerRemoveKey(k);
                foreach (var line in State.DifficultyOriginal ?? new System.Collections.Generic.List<string>()) ServerSetKey(line);
                AddLog($"0.2.x difficulty {State.Difficulty} rolled back to the server's own combat setting");
                BlotPlugin.Log.LogInfo($"Rolled back the 0.2.x difficulty '{State.Difficulty}' to the server's own combat setting.");
                State.Difficulty = "";
                State.DifficultyOriginal = null;
            }
        }

        private static void AnnounceBlessingStart(BlessingDef def, double seconds, string why, bool extended)
        {
            var span = Format(seconds);
            Announce(extended
                ? $"Blot Blessing - {def.Name} lengthened: {def.Effect} for {span} of play."
                : $"Blot Blessing - {def.Name}: {def.Effect} for {span} of play.");
            Discord.Public(extended
                ? $":sparkles: **{def.Name}** grows longer - {def.Effect}, now {span} of play."
                : $":sparkles: **{def.Name}** is upon the realm - {def.Effect} for {span} of play. Offered by the realm so far: {State.Offered}.");
        }

        // Directly on the server: the routed "SetGlobalKey" RPC is registered in
        // ZoneSystem.Start, which may not have run yet when the world loads.
        // SendGlobalKeys goes through ServerGuard's per-peer patch when it is active.
        public static void ServerSetKey(string line)
        {
            var zs = ZoneSystem.instance;
            if (zs == null) return;
            var lower = line.ToLowerInvariant();
            if (zs.m_globalKeys.Contains(lower)) return;
            zs.GlobalKeyAdd(line);
            if (ZNet.instance != null && ZNet.instance.GetPeers().Count > 0) zs.SendGlobalKeys(0L);
            CheckRitesReady();
        }

        public static void ServerRemoveKey(string name)
        {
            var zs = ZoneSystem.instance;
            if (zs == null) return;
            if (zs.GlobalKeyRemove(name.ToLowerInvariant()) && ZNet.instance != null && ZNet.instance.GetPeers().Count > 0)
                zs.SendGlobalKeys(0L);
        }

        private static bool TryParseKey(string s, out GlobalKeys key)
        {
            key = GlobalKeys.NonServerOption;
            if (string.IsNullOrEmpty(s)) return false;
            foreach (GlobalKeys k in Enum.GetValues(typeof(GlobalKeys)))
            {
                if (k >= GlobalKeys.NonServerOption) break;
                if (string.Equals(k.ToString(), s.Trim(), StringComparison.OrdinalIgnoreCase)) { key = k; return true; }
            }
            return false;
        }

        public static string Format(double seconds)
        {
            if (seconds < 0) seconds = 0;
            var t = TimeSpan.FromSeconds(seconds);
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours} h {t.Minutes:00} min";
            if (t.TotalMinutes >= 1) return $"{t.Minutes} min";
            return $"{t.Seconds} s";
        }
    }
}
