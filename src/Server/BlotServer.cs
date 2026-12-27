using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace Blot
{
    public enum Rite { Restock, Regrowth }

    // Everything the server owns: the pool, contributions, blessings, votes and rites.
    // Partial: one file per part (see docs/13-architecture.md).
    internal static partial class BlotServer
    {
        public static readonly Rite[] AllRites = { Rite.Restock, Rite.Regrowth };

        public static bool Active { get; private set; }
        public static long WorldUid { get; private set; }
        public static string DataDir { get; private set; } = "";

        public static BlotState State = new BlotState();
        public static ContributionsDoc Contrib = new ContributionsDoc();

        private static bool _dirty, _stateDirty;
        private static float _secondTimer, _saveTimer, _broadcastTimer;

        private static string P(string file) => Path.Combine(DataDir, file);
        public static string DirFor(long worldUid) => Path.Combine(Paths.ConfigPath, "Blot", worldUid.ToString(CultureInfo.InvariantCulture));

        // ------------------------------------------------------------ lifecycle

        // Runs right after the world loads and before locations are generated, on the
        // server (dedicated or local host).
        private static void OnWorldLoaded()
        {
            var world = ZNet.World;
            if (world == null) return;
            WorldUid = world.m_uid;
            DataDir = DirFor(WorldUid);
            Directory.CreateDirectory(DataDir);

            // This world's own record: a fresh read every time a world starts, so a world the
            // player hosts and a server they join never share points.
            State = YamlIO.Load<BlotState>(P("state.yaml"));
            Contrib = YamlIO.Load<ContributionsDoc>(P("contributions.yaml"));
            State.RitesAnnouncedReady.RemoveAll(n => !TryParseRite(n, out _));
            LoadRites();                      // ServerRiteStore.cs
            Active = true;

            foreach (var m in Tables.LoadAll()) ReportTables(m);

            RollBackLegacyRewards();          // ServerBlessings.cs: 0.2.x permanent blessing / difficulty
            RestoreBlessingsAtBoot();         // ServerBlessings.cs

            BlotPlugin.Log.LogInfo($"Blot server active: world {world.m_name} ({WorldUid}), pool {State.Pool}, offered {State.Offered}.");
            MarkDirty(state: true);
        }

        private static void OnShutdown()
        {
            if (!Active) return;
            SaveAll();
            Active = false;
            ClearVote();
            // Drop this world's record from memory: nothing of it may leak into the next session.
            State = new BlotState();
            Contrib = new ContributionsDoc();
            _rites = new RitesDoc();
            _resumed = false;
            _finishedAtSave.Clear();
            DataDir = "";
            WorldUid = 0;
        }

        // A table (re)load: always logged; mistakes also go to the Blot log and admin Discord.
        public static void ReportTables(Tables.Message m)
        {
            if (m == null) return;
            if (m.Error)
            {
                BlotPlugin.Log.LogError(m.Text);
                AddLog(m.Text);
                Discord.Admin(":warning: " + m.Text);
            }
            else BlotPlugin.Log.LogInfo(m.Text);
        }

        public static void SaveAll()
        {
            if (!Active || string.IsNullOrEmpty(DataDir)) return;
            YamlIO.Save(P("state.yaml"), State);
            YamlIO.Save(P("contributions.yaml"), Contrib);
            _dirty = false;
        }

        public static void MarkDirty(bool state = false)
        {
            _dirty = true;
            if (state) _stateDirty = true;
        }

        public static void AddLog(string line)
        {
            State.Log.Add($"{DateTime.UtcNow:yyyy-MM-dd HH:mm} {line}");
            if (State.Log.Count > 200) State.Log.RemoveRange(0, State.Log.Count - 200);
            _dirty = true;
        }

        // ------------------------------------------------------------ tick

        public static void Tick()
        {
            if (!Active) return;
            if (ZNet.instance == null || !ZNet.instance.IsServer()) { Active = false; return; }

            float dt = Time.unscaledDeltaTime;
            _secondTimer += dt;
            _saveTimer += dt;
            _broadcastTimer += dt;

            if (_secondTimer >= 1f)
            {
                double secs = _secondTimer;
                _secondTimer = 0f;
                TickBlessings(secs);      // ServerBlessings.cs
                TickVote(secs);           // ServerRites.cs
                TickRites((float)secs);   // ServerRiteStore.cs

                var changed = Tables.CheckForChanges();          // live offerings.yaml / blessings.yaml
                if (changed != null)
                {
                    foreach (var m in changed)
                    {
                        ReportTables(m);
                        if (!m.Error) AddLog(m.Text);
                    }
                    MarkDirty(state: true);
                }
            }

            if (_saveTimer >= 5f)
            {
                _saveTimer = 0f;
                if (_dirty) SaveAll();
            }

            if ((_stateDirty && _broadcastTimer >= 1f) || _broadcastTimer >= 10f)
            {
                _broadcastTimer = 0f;
                _stateDirty = false;
                BroadcastState();
            }
        }

        // ------------------------------------------------------------ rules

        public static int Cost(Rite r) => r == Rite.Restock ? BlotConfig.RestockCost.Value : BlotConfig.RegrowthCost.Value;

        public static string GateKey(Rite r) => r == Rite.Restock ? BlotConfig.RestockGate.Value : BlotConfig.RegrowthGate.Value;

        public static bool GateOpen(Rite r)
        {
            var key = (GateKey(r) ?? "").Trim();
            return key.Length == 0 || (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(key));
        }

        public static string RiteName(Rite r) => r.ToString();

        public static bool TryParseRite(string s, out Rite rite)
        {
            rite = Rite.Restock;
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "restock": case "1": case "i": rite = Rite.Restock; return true;
                case "regrowth": case "2": case "ii": rite = Rite.Regrowth; return true;
                default: return false;
            }
        }

        public static AccountContribution GetContribution(string account, string name, bool create)
        {
            if (string.IsNullOrEmpty(account)) return null;
            if (!Contrib.Accounts.TryGetValue(account, out var c))
            {
                if (!create) return null;
                c = new AccountContribution();
                Contrib.Accounts[account] = c;
            }
            if (!string.IsNullOrEmpty(name)) c.Name = name;
            return c;
        }

        public static int ContributionOf(string account) => GetContribution(account, null, false)?.Total ?? 0;

        // Why this rite can't be performed right now, or null when it can.
        public static string RiteBlocker(Rite r, string proposerAccount, bool ignoreCost)
        {
            if (!RitesReady) return "the world is still waking";
            if (JobRunning) return "a rite is still running";
            if (!ignoreCost && State.Pool < Cost(r)) return $"the pool holds {State.Pool}/{Cost(r)}";
            if (!GateOpen(r)) return $"its boss has not fallen ({GateKey(r)})";
            if (proposerAccount != null && ContributionOf(proposerAccount) < BlotConfig.RiteMinContribution.Value)
                return $"you must offer at least {BlotConfig.RiteMinContribution.Value} points first";
            return null;
        }

        // ------------------------------------------------------------ state sync

        public static void BroadcastState()
        {
            foreach (var w in Accounts.Online()) SendStateTo(w);
        }

        public static void SendStateTo(Who w)
        {
            if (w == null) return;
            var pkg = new ZPackage();
            pkg.Write(4);                                    // payload version (0.3.0)
            pkg.Write(State.Pool);
            pkg.Write(State.Offered);
            pkg.Write(BlotConfig.MilestoneEvery.Value);

            pkg.Write(AllRites.Length);
            foreach (var r in AllRites)
            {
                pkg.Write(RiteName(r));
                pkg.Write(Cost(r));
                pkg.Write(GateOpen(r));
                pkg.Write(RiteBlocker(r, w.Account, false) ?? "");
            }

            pkg.Write(State.Blessings.Count);
            foreach (var b in State.Blessings)
            {
                var def = Tables.FindBlessing(b.Id);
                pkg.Write(def != null ? def.Name : b.Id);
                pkg.Write(def != null ? def.Effect : "");
                pkg.Write((float)b.SecondsLeft);
            }

            WriteVote(pkg, w.Account);                       // ServerRites.cs

            // Personal part.
            var c = GetContribution(w.Account, null, false);
            pkg.Write(c?.Total ?? 0);
            pkg.Write(BlotConfig.DailyCapEnabled.Value ? BlotConfig.DailyCapPoints.Value : 0);
            pkg.Write(c != null && c.CapDay == CapDay() ? c.CapUsed : 0);

            Net.ToClient(w.Uid, Net.State, pkg);
        }

        // Centre message + chat line for everyone online.
        public static void Announce(string text) => Net.NoticeTo(0L, text);

        // ------------------------------------------------------------ patches

        [HarmonyPatch(typeof(ZoneSystem), "GenerateLocationsIfNeeded")]
        private static class Patch_GenerateLocationsIfNeeded
        {
            private static void Prefix()
            {
                try
                {
                    if (ZNet.instance != null && ZNet.instance.IsServer()) OnWorldLoaded();
                }
                catch (Exception ex) { BlotPlugin.Log.LogError($"Blot world load failed: {ex}"); }
            }
        }

        [HarmonyPatch(typeof(ZNet), "Shutdown")]
        private static class Patch_ZNet_Shutdown
        {
            private static void Prefix()
            {
                try { OnShutdown(); }
                catch (Exception ex) { BlotPlugin.Log.LogError($"Blot shutdown save failed: {ex}"); }
            }
        }

        // State goes out as soon as a player's peer is ready.
        [HarmonyPatch(typeof(ZNet), "RPC_CharacterID")]
        private static class Patch_ZNet_CharacterID
        {
            private static void Postfix(ZRpc rpc)
            {
                try
                {
                    if (!Active || ZNet.instance == null || !ZNet.instance.IsServer()) return;
                    var peer = ZNet.instance.GetPeer(rpc);
                    if (peer == null) return;
                    SendStateTo(Accounts.FromPeer(peer));
                }
                catch (Exception ex) { BlotPlugin.Log.LogWarning($"Peer ready sync failed: {ex.Message}"); }
            }
        }

        // Rite readiness changes when a gate key appears.
        [HarmonyPatch(typeof(ZoneSystem), "RPC_SetGlobalKey")]
        private static class Patch_RPC_SetGlobalKey
        {
            private static void Postfix()
            {
                try { if (Active) { CheckRitesReady(); MarkDirty(state: true); } }
                catch (Exception ex) { BlotPlugin.Log.LogWarning($"Rite readiness check failed: {ex.Message}"); }
            }
        }
    }
}
