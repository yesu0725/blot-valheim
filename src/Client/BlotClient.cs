using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace Blot
{
    // What a player's game knows and shows: the server's state (Blot_State), the
    // Obliterator hover text, and Alt + Use for the Rite panel.
    internal static class BlotClient
    {
        public class RiteInfo { public string Name; public int Cost; public bool GateOpen; public string Blocker; }
        public class BlessingInfo { public string Name, Effect; public float SecondsLeft; }

        public class ClientState
        {
            public bool Received;
            public int Pool, Offered, MilestoneEvery;
            public List<RiteInfo> Rites = new List<RiteInfo>();
            public List<BlessingInfo> Blessings = new List<BlessingInfo>();
            public bool VoteOpen; public int VoteId; public string VoteRite = "", VoteProposer = "";
            public float VoteSeconds; public int VoteYes, VoteNo, VoteEligible; public bool CanVote, HaveVoted;
            public int MyOffered, CapPoints, CapUsed;
            public float ReceivedAt;
        }

        public static ClientState S = new ClientState();

        // ------------------------------------------------------------ tick

        public static void Tick()
        {
            if (ZNet.instance == null || ZRoutedRpc.instance == null || Game.instance == null) ResetSession();
        }

        private static void ResetSession()
        {
            if (!S.Received) return;
            S = new ClientState();
            BlotGui.CloseAll();
        }

        // ------------------------------------------------------------ server messages

        public static void OnState(ZPackage pkg)
        {
            var s = new ClientState { Received = true, ReceivedAt = Time.time };
            int ver = pkg.ReadInt();
            if (ver < 4) return;                             // a 0.2.x server; Jotunn's version check stops this anyway
            s.Pool = pkg.ReadInt();
            s.Offered = pkg.ReadInt();
            s.MilestoneEvery = pkg.ReadInt();
            int nr = pkg.ReadInt();
            for (int i = 0; i < nr; i++)
                s.Rites.Add(new RiteInfo { Name = pkg.ReadString(), Cost = pkg.ReadInt(), GateOpen = pkg.ReadBool(), Blocker = pkg.ReadString() });
            int nb = pkg.ReadInt();
            for (int i = 0; i < nb; i++) s.Blessings.Add(new BlessingInfo { Name = pkg.ReadString(), Effect = pkg.ReadString(), SecondsLeft = pkg.ReadSingle() });
            s.VoteOpen = pkg.ReadBool();
            if (s.VoteOpen)
            {
                s.VoteId = pkg.ReadInt();
                s.VoteRite = pkg.ReadString();
                s.VoteProposer = pkg.ReadString();
                s.VoteSeconds = pkg.ReadSingle();
                s.VoteYes = pkg.ReadInt();
                s.VoteNo = pkg.ReadInt();
                s.VoteEligible = pkg.ReadInt();
                s.CanVote = pkg.ReadBool();
                s.HaveVoted = pkg.ReadBool();
            }
            s.MyOffered = pkg.ReadInt();
            s.CapPoints = pkg.ReadInt();
            s.CapUsed = pkg.ReadInt();
            S = s;
        }

        public static void OnReply(ZPackage pkg) => Print(pkg.ReadString());

        public static void OnNotice(ZPackage pkg)
        {
            bool center = pkg.ReadBool();
            var text = pkg.ReadString();
            if (center && Player.m_localPlayer != null) Player.m_localPlayer.Message(MessageHud.MessageType.Center, text);
            Print("[Blot] " + text, chatOnly: true);
        }

        // Lines go to the chat window and the F5 console.
        public static void Print(string text, bool chatOnly = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (var line in text.Split('\n'))
            {
                try { if (Chat.instance != null) Chat.instance.AddString(line); } catch { }
                if (chatOnly) continue;
                try { if (global::Console.instance != null) global::Console.instance.AddString(line); } catch { }
            }
        }

        public static string SendCommand(string text)
        {
            if (ZRoutedRpc.instance == null || ZNet.instance == null) return "Not connected to a world.";
            var pkg = new ZPackage();
            pkg.Write(text);
            Net.ToServer(Net.Command, pkg);
            return null;
        }

        // ------------------------------------------------------------ Obliterator text

        public static string LeverText()
        {
            if (!S.Received) return "";
            var sb = new StringBuilder();
            sb.Append($"\n<color=#E0C078>Blot</color> - pool {S.Pool}");
            foreach (var r in S.Rites)
            {
                bool ready = string.IsNullOrEmpty(r.Blocker);
                sb.Append($"  |  {r.Name} {(ready ? "<color=#7CFC7C>ready</color>" : (r.GateOpen ? $"{Math.Min(S.Pool, r.Cost)}/{r.Cost}" : "sealed"))}");
            }
            if (S.CapPoints > 0) sb.Append($"\nYour offerings today: {S.CapUsed}/{S.CapPoints}");
            // The game's "alt" interact is the AltPlace key (Left Shift by default) - shown by
            // its own label, as vanilla does on item stands and saddles.
            sb.Append(ZInput.IsNonClassicFunctionality() && ZInput.IsGamepadActive()
                ? "\n[<color=yellow><b>$KEY_AltKeys + $KEY_Use</b></color>] Rites"
                : "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Rites");
            return Localization.instance != null ? Localization.instance.Localize(sb.ToString()) : sb.ToString();
        }

        // ------------------------------------------------------------ patches

        [HarmonyPatch(typeof(Incinerator), nameof(Incinerator.GetLeverHoverText))]
        private static class Patch_LeverHover
        {
            private static void Postfix(ref string __result)
            {
                try { __result += LeverText(); } catch { }
            }
        }

        // Alt + Use on the Obliterator lever opens the Rite panel instead of burning.
        [HarmonyPatch(typeof(Switch), nameof(Switch.Interact))]
        private static class Patch_SwitchInteract
        {
            private static bool Prefix(Switch __instance, bool hold, bool alt, ref bool __result)
            {
                try
                {
                    // alt = AltPlace (Left Shift); Left/Right Alt + Use works too, since players read "Alt".
                    bool altKey = alt || ZInput.GetKey(KeyCode.LeftAlt) || ZInput.GetKey(KeyCode.RightAlt);
                    if (!altKey || hold || __instance.GetComponentInParent<Incinerator>() == null) return true;
                    BlotGui.OpenRites();
                    __result = true;
                    return false;
                }
                catch { return true; }
            }
        }
    }
}
