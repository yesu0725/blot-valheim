using System;
using HarmonyLib;

namespace Blot
{
    // All Blót traffic is routed RPCs carrying a ZPackage. Registered once per ZNet (the
    // routed-RPC object is created in ZNet.Awake), on both sides; each handler checks
    // which side it is running on. On a local world the host invokes its own handlers.
    internal static class Net
    {
        // client -> server
        public const string Offering = "Blot_Offering";
        public const string Command = "Blot_Command";
        public const string Vote = "Blot_Vote";
        // server -> client
        public const string State = "Blot_State";
        public const string Reply = "Blot_Reply";
        public const string Notice = "Blot_Notice";

        public static long ServerId => ZRoutedRpc.instance != null ? ZRoutedRpc.instance.GetServerPeerID() : 0L;

        public static void ToServer(string rpc, ZPackage pkg)
        {
            if (ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ServerId, rpc, pkg);
        }

        public static void ToClient(long uid, string rpc, ZPackage pkg)
        {
            if (ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(uid, rpc, pkg);
        }

        // Centre message (+ chat line) on one client, or everyone with uid 0.
        public static void NoticeTo(long uid, string text, bool center = true)
        {
            var pkg = new ZPackage();
            pkg.Write(center);
            pkg.Write(text ?? "");
            if (uid == 0L) ZRoutedRpc.instance?.InvokeRoutedRPC(ZRoutedRpc.Everybody, Notice, pkg);
            else ToClient(uid, Notice, pkg);
        }

        private static void Register()
        {
            var r = ZRoutedRpc.instance;
            r.Register<ZPackage>(Offering, (s, p) => Guard(() => BlotServer.OnOffering(s, p)));
            r.Register<ZPackage>(Command, (s, p) => Guard(() => BlotServer.OnCommand(s, p)));
            r.Register<ZPackage>(Vote, (s, p) => Guard(() => BlotServer.OnVote(s, p)));

            r.Register<ZPackage>(State, (s, p) => Guard(() => BlotClient.OnState(p)));
            r.Register<ZPackage>(Reply, (s, p) => Guard(() => BlotClient.OnReply(p)));
            r.Register<ZPackage>(Notice, (s, p) => Guard(() => BlotClient.OnNotice(p)));
        }

        private static void Guard(Action a)
        {
            try { a(); }
            catch (Exception ex) { BlotPlugin.Log.LogError($"RPC handler: {ex}"); }
        }

        [HarmonyPatch(typeof(ZNet), "Awake")]
        private static class Patch_ZNet_Awake
        {
            private static void Postfix()
            {
                try { Register(); }
                catch (Exception ex) { BlotPlugin.Log.LogError($"RPC registration failed: {ex}"); }
            }
        }
    }
}
