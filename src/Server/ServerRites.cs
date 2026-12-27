using System;
using System.Collections.Generic;
using System.Linq;

namespace Blot
{
    // Proposing, voting on and performing rites (docs/01-cycle-and-tiers.md).
    internal static partial class BlotServer
    {
        private class RiteVote
        {
            public int Id;
            public Rite Rite;
            public string ProposerAccount = "";
            public string ProposerName = "";
            public double SecondsLeft;
            public readonly Dictionary<string, bool> Votes = new Dictionary<string, bool>();
            // `blot test vote`: simulated eligible voters (null = has not voted).
            public readonly Dictionary<string, bool?> Fake = new Dictionary<string, bool?>();
        }

        private static RiteVote _vote;
        private static int _nextVoteId = 1;
        private static readonly Dictionary<string, DateTime> _voteCooldown = new Dictionary<string, DateTime>();

        private static void ClearVote() => _vote = null;

        // Online accounts that may vote: have offered at least riteMinContribution points.
        private static List<Who> EligibleVoters()
        {
            var seen = new HashSet<string>();
            var list = new List<Who>();
            foreach (var w in Accounts.Online())
            {
                if (string.IsNullOrEmpty(w.Account) || !seen.Add(w.Account)) continue;
                if (ContributionOf(w.Account) >= BlotConfig.RiteMinContribution.Value) list.Add(w);
            }
            return list;
        }

        // A player asks for a rite (Rite panel or `blot rite <name>`).
        public static string Propose(Who who, Rite rite)
        {
            if (_vote != null) return $"A vote on {RiteName(_vote.Rite)} is already open.";
            var block = RiteBlocker(rite, who.Account, false);
            if (block != null) return $"{RiteName(rite)} cannot be performed: {block}.";
            if (_voteCooldown.TryGetValue(who.Account, out var until) && until > DateTime.UtcNow)
                return $"Your last proposal failed - wait {Math.Ceiling((until - DateTime.UtcNow).TotalMinutes)} min.";

            if (!BlotConfig.RiteVote.Value)
            {
                Perform(rite, who.Account, who.Name, "", false);
                return $"{RiteName(rite)} performed.";
            }

            _vote = new RiteVote
            {
                Id = _nextVoteId++,
                Rite = rite,
                ProposerAccount = who.Account,
                ProposerName = who.Name,
                SecondsLeft = Math.Max(10, BlotConfig.RiteVoteSeconds.Value),
            };
            _vote.Votes[who.Account] = true;

            var eligible = EligibleVoters();
            if (eligible.Count <= 1 || !eligible.Any(e => e.Account != who.Account))
            {
                ResolveVote(force: true);
                return $"{RiteName(rite)} passes - you are the only voter online.";
            }

            Announce($"{who.Name} proposes {RiteName(rite)} - it costs {Cost(rite)} of the pool's {State.Pool}. Vote with /blot yes or /blot no - {_vote.SecondsLeft:0} s.");
            Discord.Public($":ballot_box: **{who.Name}** proposes **{RiteName(rite)}** ({Cost(rite)} of the pool's {State.Pool}). Online contributors have {_vote.SecondsLeft / 60.0:0.#} min to vote.");
            MarkDirty(state: true);
            return "Vote opened.";
        }

        public static string CastVote(Who who, bool yes)
        {
            if (_vote == null) return "No vote is open.";
            if (!EligibleVoters().Any(w => w.Account == who.Account))
                return $"Only players who offered at least {BlotConfig.RiteMinContribution.Value} points can vote.";
            _vote.Votes[who.Account] = yes;
            MarkDirty(state: true);
            ResolveVote(force: false);
            return yes ? "You voted yes." : "You voted no.";
        }

        public static void OnVote(long sender, ZPackage pkg)
        {
            var who = Accounts.FromSender(sender);
            if (who == null || !Active) return;
            int id = pkg.ReadInt();
            bool yes = pkg.ReadBool();
            if (_vote == null || _vote.Id != id) return;
            Net.NoticeTo(who.Uid, CastVote(who, yes), center: false);
        }

        private static void TickVote(double secs)
        {
            if (_vote == null) return;
            _vote.SecondsLeft -= secs;
            ResolveVote(force: false);
            if (_vote != null && _vote.SecondsLeft <= 0) FailVote("time ran out");
        }

        // Passes on yes from more than half of the eligible voters online; fails when a
        // majority can no longer be reached. Leavers are simply not counted.
        private static void ResolveVote(bool force)
        {
            if (_vote == null) return;
            var eligible = EligibleVoters().Select(w => w.Account).ToList();
            if (!eligible.Contains(_vote.ProposerAccount)) eligible.Add(_vote.ProposerAccount);
            int n = eligible.Count + _vote.Fake.Count;
            int yes = eligible.Count(a => _vote.Votes.TryGetValue(a, out var v) && v) + _vote.Fake.Values.Count(v => v == true);
            int no = eligible.Count(a => _vote.Votes.TryGetValue(a, out var v) && !v) + _vote.Fake.Values.Count(v => v == false);
            int need = n / 2 + 1;

            if (force || yes >= need)
            {
                var v = _vote;
                _vote = null;
                var block = RiteBlocker(v.Rite, null, false);
                if (block != null)
                {
                    Announce($"The vote passed, but {RiteName(v.Rite)} can no longer be performed: {block}.");
                    return;
                }
                var tally = n > 1 ? $"vote {yes}/{n}" : "";
                if (n > 1) Announce($"The vote on {RiteName(v.Rite)} passed ({yes}/{n}).");
                Perform(v.Rite, v.ProposerAccount, v.ProposerName, tally, false);
                return;
            }
            if (n - no < need) FailVote($"{no} voted no");
        }

        private static void FailVote(string why)
        {
            if (_vote == null) return;
            var v = _vote;
            _vote = null;
            var eligible = EligibleVoters().Count + v.Fake.Count;
            int yes = v.Votes.Count(kv => kv.Value) + v.Fake.Values.Count(x => x == true);
            _voteCooldown[v.ProposerAccount] = DateTime.UtcNow.AddMinutes(BlotConfig.RiteVoteCooldownMinutes.Value);
            Announce($"The {RiteName(v.Rite)} proposal failed ({yes} yes / {eligible} eligible, {why}). The pool is untouched.");
            Discord.Public($":x: The **{RiteName(v.Rite)}** proposal failed ({yes} yes / {eligible} eligible). The pool is untouched.");
            MarkDirty(state: true);
        }

        public static string CancelVote()
        {
            if (_vote == null) return "No vote is open.";
            FailVote("cancelled by an admin");
            return "Vote cancelled.";
        }

        private static void WriteVote(ZPackage pkg, string account)
        {
            pkg.Write(_vote != null);
            if (_vote == null) return;
            var eligible = EligibleVoters();
            pkg.Write(_vote.Id);
            pkg.Write(RiteName(_vote.Rite));
            pkg.Write(_vote.ProposerName);
            pkg.Write((float)_vote.SecondsLeft);
            pkg.Write(_vote.Votes.Count(kv => kv.Value) + _vote.Fake.Values.Count(x => x == true));
            pkg.Write(_vote.Votes.Count(kv => !kv.Value) + _vote.Fake.Values.Count(x => x == false));
            pkg.Write(eligible.Count + _vote.Fake.Count);
            pkg.Write(eligible.Any(w => w.Account == account));
            pkg.Write(_vote.Votes.ContainsKey(account));
        }

        // Spends the rite's COST from the pool (owner decision 2026-10-02: the rest stays for
        // the next rite) and starts it. An admin `blot perform` costs nothing.
        public static void Perform(Rite rite, string account, string name, string tally, bool forcedByAdmin)
        {
            int spent = forcedByAdmin ? 0 : Math.Min(State.Pool, Cost(rite));
            State.Pool -= spent;
            // Rites the pool can no longer pay for are announced again when it can.
            State.RitesAnnouncedReady.RemoveAll(n => TryParseRite(n, out var r) && RiteBlocker(r, null, false) != null);
            if (!State.RitesPerformed.Contains(rite.ToString())) State.RitesPerformed.Add(rite.ToString());
            AddLog($"{RiteName(rite)} performed by {name} ({account}), {spent} spent, pool now {State.Pool}{(tally.Length > 0 ? ", " + tally : "")}{(forcedByAdmin ? ", admin" : "")}");
            MarkDirty(state: true);

            var by = $"**{name}** performed **{RiteName(rite)}**{(tally.Length > 0 ? " - " + tally : "")} ({spent} spent, pool {State.Pool} left)";
            switch (rite)
            {
                case Rite.Restock:
                    Announce($"{name} performed Restock. Looted places refill.");
                    Discord.Public($":scroll: {by}. Looted places refill.");
                    SetWorldKey("blot_rite_restock");
                    StartJob(RestockJob(0f, UnityEngine.Vector3.zero, false, rec: BeginRite(rite)));
                    break;
                case Rite.Regrowth:
                    Announce($"{name} performed Regrowth. The wild grows back.");
                    Discord.Public($":herb: {by}. The wild grows back.");
                    SetWorldKey("blot_rite_regrowth");
                    StartJob(RegrowthJob(0f, UnityEngine.Vector3.zero, false, rec: BeginRite(rite)));
                    break;
            }
        }

        // "The gods will accept a Regrowth rite" - once per rite per pool fill.
        private static void CheckRitesReady()
        {
            if (!Active) return;
            foreach (Rite r in AllRites)
            {
                if (State.RitesAnnouncedReady.Contains(r.ToString())) continue;
                if (RiteBlocker(r, null, false) != null) continue;
                State.RitesAnnouncedReady.Add(r.ToString());
                Announce($"The gods will accept a {RiteName(r)} rite (pool {State.Pool}).");
                Discord.Public($":crystal_ball: The gods will accept a **{RiteName(r)}** rite (pool {State.Pool}).");
                MarkDirty(state: true);
            }
        }

        private static void SetWorldKey(string key)
        {
            try { ServerSetKey(key); } catch { }
        }
    }
}
