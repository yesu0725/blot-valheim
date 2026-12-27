using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;
using UnityEngine.Rendering;

namespace Blot
{
    // Blót. One DLL on the server and on every client.
    //
    // Sides are decided at RUNTIME, not at load: a local world is server and client in
    // one process. Server logic runs when ZNet.instance.IsServer(); client logic runs
    // when there is a local player. See CLAUDE.md for the invariants.
    [BepInPlugin(Guid, ModName, Version)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [BepInDependency("com.taeguk.valheim.serverguard", BepInDependency.DependencyFlags.SoftDependency)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class BlotPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.taeguk.valheim.blot";
        public const string ModName = "Blot";
        public const string Version = "0.3.2";

        public static BlotPlugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }

        // True for a headless (dedicated) server process. ZNet.IsDedicated() is hard-coded to
        // true in the server build, so it cannot tell a local world from a dedicated one.
        public static bool IsHeadless { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            try { IsHeadless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null; }
            catch { IsHeadless = false; }

            BlotConfig.Bind(Config);
            // offerings.yaml / blessings.yaml are loaded only when this machine runs a world
            // (BlotServer.OnWorldLoaded): a player joining a server never reads its own copies.

            _harmony = new Harmony(Guid);
            _harmony.PatchAll(Assembly.GetExecutingAssembly());
            OfferingCapture.Apply(_harmony);

            CommandManager.Instance.AddConsoleCommand(new BlotCommand());

            Log.LogInfo($"Blot {Version} loaded ({(IsHeadless ? "headless server" : "game client")}).");
        }

        private void Update()
        {
            try { BlotServer.Tick(); }
            catch (Exception ex) { Log.LogError($"Server tick: {ex}"); }
            try { BlotClient.Tick(); }
            catch (Exception ex) { Log.LogError($"Client tick: {ex}"); }
            try { BlotGui.Tick(); }
            catch (Exception ex) { Log.LogError($"GUI tick: {ex}"); }
        }

        private void OnDestroy()
        {
            try { BlotServer.SaveAll(); } catch { }
            _harmony?.UnpatchSelf();
        }
    }
}
