using System;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;

namespace Blot
{
    // The Rite panel (AltPlace/Left Shift + Use on the Obliterator lever) and the vote popup -
    // uGUI panels in the inventory's own look (UiKit). Panels are rebuilt whenever a new
    // Blot_State arrives (and once a second for the vote timer).
    internal static class BlotGui
    {
        private static bool _ritesOpen;
        private static int _confirm = -1;
        private static int _dismissedVote = -1;

        private static GameObject _rites, _vote;
        private static object _ritesBuiltFor, _voteBuiltFor;
        private static int _ritesBuiltConfirm = -2;
        private static float _voteBuiltAt;
        private static bool _blocked;

        public static void OpenRites()
        {
            _ritesOpen = true;
            _confirm = -1;
            _ritesBuiltFor = null;
        }

        public static void CloseAll()
        {
            _ritesOpen = false;
            Destroy(ref _rites);
            Destroy(ref _vote);
            SetBlock(false);
        }

        private static void CloseRites()
        {
            _ritesOpen = false;
            Destroy(ref _rites);
        }

        // Windows that need the mouse.
        public static bool Blocking => _ritesOpen;

        private static bool VoteVisible
        {
            get
            {
                var s = BlotClient.S;
                return s.VoteOpen && s.CanVote && !s.HaveVoted && _dismissedVote != s.VoteId;
            }
        }

        public static void Tick()
        {
            if (BlotPlugin.IsHeadless) return;
            if (Player.m_localPlayer == null || !UiKit.Ready)
            {
                if (_rites != null || _vote != null || _blocked) CloseAll();
                return;
            }

            // Rite panel
            if (_ritesOpen)
            {
                if (_rites == null) { _rites = UiKit.Panel("BlotRites", 560f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero); _ritesBuiltFor = null; }
                if (_ritesBuiltFor != BlotClient.S || _ritesBuiltConfirm != _confirm) BuildRites();
            }
            else Destroy(ref _rites);

            // Vote popup
            if (VoteVisible)
            {
                if (_vote == null) { _vote = UiKit.Panel("BlotVote", 400f, new Vector2(1f, 0.75f), new Vector2(1f, 1f), new Vector2(-40f, 0f)); _voteBuiltFor = null; }
                if (_voteBuiltFor != BlotClient.S || Time.time - _voteBuiltAt > 1f) BuildVote();
            }
            else Destroy(ref _vote);

            SetBlock(Blocking);
        }

        private static void SetBlock(bool block)
        {
            if (block == _blocked) return;
            _blocked = block;
            try { GUIManager.BlockInput(block); } catch { }
        }

        private static void Destroy(ref GameObject go)
        {
            if (go != null) UnityEngine.Object.Destroy(go);
            go = null;
        }

        // Esc closes the top Blot window instead of opening the game menu.
        [HarmonyPatch(typeof(Menu), "Update")]
        private static class Patch_MenuUpdate
        {
            private static bool Prefix()
            {
                try
                {
                    if (!Blocking || !ZInput.GetKeyDown(KeyCode.Escape)) return true;
                    CloseRites();
                    return false;
                }
                catch { return true; }
            }
        }

        [HarmonyPatch(typeof(Player), "TakeInput")]
        private static class Patch_PlayerTakeInput
        {
            private static void Postfix(ref bool __result) { if (Blocking) __result = false; }
        }

        [HarmonyPatch(typeof(PlayerController), "TakeInput")]
        private static class Patch_ControllerTakeInput
        {
            private static void Postfix(ref bool __result) { if (Blocking) __result = false; }
        }

        // ------------------------------------------------------------ Rite panel

        private static void BuildRites()
        {
            var s = BlotClient.S;
            _ritesBuiltFor = s;
            _ritesBuiltConfirm = _confirm;
            UiKit.Clear(_rites);
            var p = _rites.transform;

            UiKit.Header(p, "Rites of the Blot");
            if (!s.Received)
            {
                UiKit.Body(p, "No word from the server yet.");
                UiKit.Button(p, "Close", CloseRites);
                return;
            }

            UiKit.Body(p, $"Pool {UiKit.Orange(s.Pool.ToString())}    Offered {s.Offered}");
            UiKit.Small(p, $"Your offerings: {s.MyOffered}{(s.CapPoints > 0 ? $", {s.CapUsed}/{s.CapPoints} today" : "")}");
            UiKit.Space(p, 8f);

            for (int i = 0; i < s.Rites.Count; i++)
            {
                var r = s.Rites[i];
                int index = i;
                bool ready = string.IsNullOrEmpty(r.Blocker);
                var row = UiKit.Row(p);
                var label = UiKit.Body(row, $"{UiKit.Orange(r.Name)}  -  cost {r.Cost}\n{(ready ? "Ready" : UiKit.Grey(r.Blocker))}");
                UiKit.Grow(label);
                bool can = ready && !s.VoteOpen;
                if (_confirm == index)
                    UiKit.Button(row, "Confirm", () => { BlotClient.SendCommand("blot rite " + r.Name.ToLowerInvariant()); _confirm = -1; CloseRites(); }, can, 130f);
                else
                    UiKit.Button(row, "Perform", () => { _confirm = index; }, can, 130f);
                if (_confirm == index)
                    UiKit.Small(p, $"If the vote passes this spends {r.Cost} of the pool ({s.Pool}).");
            }

            UiKit.Space(p, 8f);
            if (s.Blessings.Count == 0) UiKit.Small(p, UiKit.Grey("No blessing is upon the realm."));
            foreach (var b in s.Blessings)
                UiKit.Small(p, $"Blessing: {b.Name} - {b.Effect}, {BlotServer.Format(b.SecondsLeft)} left");
            if (s.VoteOpen) UiKit.Small(p, $"Vote on {s.VoteRite}: {s.VoteYes} yes / {s.VoteNo} no of {s.VoteEligible}");

            UiKit.Space(p, 10f);
            var bottom = UiKit.Row(p);
            UiKit.Grow(UiKit.Small(bottom, UiKit.Grey("Esc to close")));
            UiKit.Button(bottom, "Close", CloseRites, true, 130f);
        }

        // ------------------------------------------------------------ vote popup

        private static void BuildVote()
        {
            var s = BlotClient.S;
            _voteBuiltFor = s;
            _voteBuiltAt = Time.time;
            UiKit.Clear(_vote);
            var p = _vote.transform;
            UiKit.Header(p, "Rite vote");
            UiKit.Body(p, $"{s.VoteProposer} proposes {UiKit.Orange(s.VoteRite)}.\nIt spends {VoteCost(s)} of the pool ({s.Pool}).");
            UiKit.Small(p, $"{s.VoteYes} yes / {s.VoteNo} no of {s.VoteEligible} - {Math.Max(0f, s.VoteSeconds - (Time.time - s.ReceivedAt)):0} s");
            var row = UiKit.Row(p);
            UiKit.Button(row, "Yes", () => Cast(true), true, 104f);
            UiKit.Button(row, "No", () => Cast(false), true, 104f);
            UiKit.Button(row, "Later", () => { _dismissedVote = s.VoteId; }, true, 104f);
        }

        private static int VoteCost(BlotClient.ClientState s)
        {
            foreach (var r in s.Rites) if (r.Name == s.VoteRite) return r.Cost;
            return 0;
        }

        private static void Cast(bool yes)
        {
            var pkg = new ZPackage();
            pkg.Write(BlotClient.S.VoteId);
            pkg.Write(yes);
            Net.ToServer(Net.Vote, pkg);
            _dismissedVote = BlotClient.S.VoteId;
        }
    }
}
