using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Blot
{
    // `blot ...` (F5 console or /blot in chat). The client sends the text; the server
    // decides and replies. Admin = the host of a local world, vanilla adminlist.txt, or
    // ServerGuard staff. Test commands run the same code as the real events.
    internal static partial class BlotServer
    {
        public static void OnCommand(long sender, ZPackage pkg)
        {
            var who = Accounts.FromSender(sender);
            if (who == null) return;
            var text = pkg.ReadString() ?? "";
            string reply;
            if (!Active) reply = "Blot is not running on this server yet.";
            else
            {
                try { reply = Dispatch(who, text.Trim()); }
                catch (Exception ex)
                {
                    BlotPlugin.Log.LogError($"Command '{text}' from {who.Name}: {ex}");
                    reply = $"Error: {ex.Message}";
                }
            }
            Reply(who, reply);
        }

        private static void Reply(Who who, string text)
        {
            var pkg = new ZPackage();
            pkg.Write(text ?? "");
            Net.ToClient(who.Uid, Net.Reply, pkg);
        }

        public static bool IsAdmin(Who who)
        {
            if (who == null) return false;
            if (who.IsHost) return true;
            try { if (ZNet.instance.IsAdmin(who.Account)) return true; } catch { }
            return ServerGuardBridge.IsStaff(who.Account);
        }

        private static string Dispatch(Who who, string text)
        {
            var a = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (a.Count > 0 && a[0].Equals("blot", StringComparison.OrdinalIgnoreCase)) a.RemoveAt(0);
            var cmd = a.Count > 0 ? a[0].ToLowerInvariant() : "help";
            var args = a.Skip(1).ToList();
            bool admin = IsAdmin(who);

            switch (cmd)
            {
                case "help": return Help(admin);
                case "me": return Me(who);
                case "status": return Status(admin);
                case "rite":
                    if (args.Count == 0 || !TryParseRite(args[0], out var rite)) return "Usage: blot rite restock|regrowth";
                    return Propose(who, rite);
                case "yes": return CastVote(who, true);
                case "no": return CastVote(who, false);
            }

            if (!admin) return $"Unknown or admin-only command `{cmd}`. Try `blot help`.";
            if (cmd != "status" && cmd != "log")
                Discord.Admin($":hammer_and_wrench: **{who.Name}** ran `blot {string.Join(" ", a)}`");

            switch (cmd)
            {
                case "points": return Points(args);
                case "perform": return AdminPerform(who, args);
                case "vote":
                    if (args.Count > 0 && args[0] == "cancel") return CancelVote();
                    return "Usage: blot vote cancel";
                case "bless": return Bless(args);
                case "reload":
                {
                    var msgs = Tables.LoadAll();
                    foreach (var m in msgs) if (m.Error) ReportTables(m);
                    MarkDirty(state: true);
                    return string.Join("\n", msgs.Select(m => m.Text));
                }
                case "log":
                {
                    int n = args.Count > 0 && int.TryParse(args[0], out var k) ? Mathf.Clamp(k, 1, 40) : 15;
                    return State.Log.Count == 0 ? "The Blot log is empty." : string.Join("\n", State.Log.Skip(Math.Max(0, State.Log.Count - n)));
                }
                case "test": return Test(who, args);
                default: return $"Unknown command `{cmd}`. Try `blot help`.";
            }
        }

        private static string Help(bool admin)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Blot commands (F5 console, or /blot in chat):");
            sb.AppendLine("  blot me                         your offerings and today's cap");
            sb.AppendLine("  blot status                     pool, rites, blessings");
            sb.AppendLine("  blot rite restock|regrowth      propose a rite (opens a vote)");
            sb.AppendLine("  blot yes | blot no              vote on the open proposal");
            if (!admin) return sb.ToString().TrimEnd();
            sb.AppendLine("Admin:");
            sb.AppendLine("  blot points add|set <n>         change the pool");
            sb.AppendLine("  blot perform <rite> [force]     perform now: no vote, no cost (force: no gate either)");
            sb.AppendLine("  blot vote cancel                close the open vote as failed");
            sb.AppendLine("  blot bless <blessing> [minutes] | blot bless end <blessing>");
            sb.AppendLine("  blot reload | blot log [n]");
            sb.AppendLine("  blot test ...                   test helpers - `blot test` lists them");
            return sb.ToString().TrimEnd();
        }

        private static string Me(Who who)
        {
            var c = GetContribution(who.Account, null, false);
            int cap = BlotConfig.DailyCapPoints.Value;
            int used = c != null && c.CapDay == CapDay() ? c.CapUsed : 0;
            var sb = new StringBuilder();
            sb.AppendLine($"{who.Name} ({who.Account})");
            sb.AppendLine($"  offered: {c?.Total ?? 0}");
            sb.Append(BlotConfig.DailyCapEnabled.Value ? $"  today: {used}/{cap}" : "  daily cap: off");
            return sb.ToString();
        }

        private static string Status(bool admin)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Blot - pool {State.Pool}, offered {State.Offered} (next blessing at {(State.MilestonesGranted + 1) * Math.Max(1, BlotConfig.MilestoneEvery.Value)})");
            foreach (Rite r in AllRites)
            {
                var block = RiteBlocker(r, null, false);
                sb.AppendLine($"  {RiteName(r),-9} cost {Cost(r),5}  gate {GateKey(r)} {(GateOpen(r) ? "open" : "closed")}  -> {(block == null ? "READY" : block)}");
            }
            if (State.Blessings.Count == 0) sb.AppendLine("  blessings: none");
            foreach (var b in State.Blessings)
            {
                var def = Tables.FindBlessing(b.Id);
                sb.AppendLine($"  blessing {(def != null ? def.Name : b.Id)}: {Format(b.SecondsLeft)} left");
            }
            if (_vote != null) sb.AppendLine($"  vote open: {RiteName(_vote.Rite)} by {_vote.ProposerName}, {_vote.SecondsLeft:0} s left");
            if (JobRunning) sb.AppendLine($"  running: {JobStatus}");
            if (admin)
            {
                sb.AppendLine($"  ServerGuard {(ServerGuardBridge.Present ? (ServerGuardBridge.ProgressionActive ? "progression on" : "present") : "absent")}, {(BlotPlugin.IsHeadless ? "dedicated" : "local")} world");
            }
            return sb.ToString().TrimEnd();
        }

        private static string Points(List<string> args)
        {
            if (args.Count < 2 || !int.TryParse(args[1], out var n)) return "Usage: blot points add|set <n>";
            int before = State.Offered;
            if (args[0] == "add") { State.Pool = Math.Max(0, State.Pool + n); if (n > 0) { State.Offered += n; CheckMilestones(before, State.Offered); } }
            else if (args[0] == "set") State.Pool = Math.Max(0, n);
            else return "Usage: blot points add|set <n>";
            CheckRitesReady();
            MarkDirty(state: true);
            return $"Pool {State.Pool}, offered {State.Offered}.";
        }

        private static string AdminPerform(Who who, List<string> args)
        {
            if (args.Count == 0 || !TryParseRite(args[0], out var rite)) return "Usage: blot perform restock|regrowth [force]";
            bool force = args.Count > 1 && args[1].Equals("force", StringComparison.OrdinalIgnoreCase);
            if (!RitesReady) return "The world is still waking - try again in a few seconds.";
            if (JobRunning) return "A rite is still running.";
            if (!force && !GateOpen(rite)) return $"Gate closed ({GateKey(rite)}). Add `force` to ignore it.";
            Perform(rite, who.Account, who.Name, "", true);
            return $"{RiteName(rite)} performed by an admin.";
        }

        private static string Bless(List<string> args)
        {
            if (args.Count == 0) return "Blessings: " + string.Join(", ", Tables.Blessings.Blessings.Select(b => b.Id));
            if (args[0] == "end") return args.Count > 1 ? EndBlessing(args[1], "admin") : "Usage: blot bless end <blessing>";
            var def = Tables.FindBlessing(args[0]);
            if (def == null) return $"No blessing `{args[0]}`. Blessings: {string.Join(", ", Tables.Blessings.Blessings.Select(b => b.Id))}";
            float minutes = args.Count > 1 && float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m : def.Minutes;
            return StartBlessing(def, minutes, "admin");
        }

        // ------------------------------------------------------------ blot test

        private static string Test(Who who, List<string> args)
        {
            var sub = args.Count > 0 ? args[0].ToLowerInvariant() : "";
            var rest = args.Skip(1).ToList();
            switch (sub)
            {
                case "offer": return TestOffer(who, rest);
                case "cap": return TestCap(who, rest);
                case "bless": return TestBless(rest);
                case "milestone":
                {
                    var def = MilestoneBlessing(State.MilestonesGranted + 1);
                    if (def == null) return "No milestone blessing configured.";
                    State.MilestonesGranted++;
                    return StartBlessing(def, def.Minutes, $"test milestone {State.MilestonesGranted}");
                }
                case "vote": return TestVote(who, rest);
                case "restock":
                case "regrowth": return TestJob(who, sub, rest);
                case "discord": return TestDiscord();
                default:
                    return "blot test offer <prefab> [count] [player] [dry] | cap reset [player] | bless <b> <min> | bless end <b> | bless tick <min>\n"
                         + "  milestone | vote <rite> [yes|no ...] | vote timeout | restock|regrowth [zone|radius <m>] [dry] | discord";
            }
        }

        private static string TestOffer(Who who, List<string> a)
        {
            if (a.Count == 0) return "Usage: blot test offer <prefab> [count] [player] [dry]";
            bool dry = a.Remove("dry");
            var prefab = a[0];
            int count = a.Count > 1 && int.TryParse(a[1], out var c) ? Math.Max(1, c) : 1;
            var target = a.Count > 2 ? Accounts.FindOnline(a[2]) : who;
            if (target == null) return $"No online player `{a[2]}`.";
            var lines = Score(target.Account, target.Name, new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(prefab, count) }, new List<int> { 0 }, !dry);
            var l = lines[0];
            return $"{(dry ? "Dry run: " : "")}{prefab} x{count} for {target.Name}: {l.Points} point(s) ({l.Why}). Pool {State.Pool}, offered {State.Offered}.";
        }

        private static string TestCap(Who who, List<string> a)
        {
            if (a.Count == 0 || a[0] != "reset") return "Usage: blot test cap reset [player]";
            var target = a.Count > 1 ? Accounts.FindOnline(a[1]) : who;
            if (target == null) return $"No online player `{a[1]}`.";
            var c = GetContribution(target.Account, target.Name, true);
            c.CapUsed = 0;
            MarkDirty(state: true);
            return $"{target.Name}'s cap for today is reset.";
        }

        private static string TestBless(List<string> a)
        {
            if (a.Count == 0) return "Usage: blot test bless <blessing> <minutes> | bless end <blessing> | bless tick <minutes>";
            if (a[0] == "end") return a.Count > 1 ? EndBlessing(a[1], "test") : "Usage: blot test bless end <blessing>";
            if (a[0] == "tick")
            {
                if (a.Count < 2 || !float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var min)) return "Usage: blot test bless tick <minutes>";
                TickBlessings(min * 60.0);
                return State.Blessings.Count == 0 ? "All blessings have ended." :
                    string.Join(", ", State.Blessings.Select(b => $"{b.Id} {Format(b.SecondsLeft)}"));
            }
            return Bless(a);
        }

        private static string TestVote(Who who, List<string> a)
        {
            if (a.Count == 0) return "Usage: blot test vote <rite> [yes|no ...] | blot test vote timeout";
            if (a[0] == "timeout")
            {
                if (_vote == null) return "No vote is open.";
                _vote.SecondsLeft = 0;
                TickVote(0);
                return "Vote timed out.";
            }
            if (!TryParseRite(a[0], out var rite)) return "Usage: blot test vote <rite> [yes|no ...]";
            if (_vote != null) return "A vote is already open.";
            var block = RiteBlocker(rite, null, false);
            if (block != null) return $"{RiteName(rite)} is not ready: {block}. Use `blot points add` first.";
            _vote = new RiteVote { Id = _nextVoteId++, Rite = rite, ProposerAccount = who.Account, ProposerName = who.Name, SecondsLeft = Math.Max(10, BlotConfig.RiteVoteSeconds.Value) };
            _vote.Votes[who.Account] = true;
            int i = 0;
            foreach (var v in a.Skip(1))
            {
                var yes = v.Equals("yes", StringComparison.OrdinalIgnoreCase) || v == "y";
                var no = v.Equals("no", StringComparison.OrdinalIgnoreCase) || v == "n";
                if (yes || no) _vote.Fake[$"test{++i}"] = yes;
                else if (v == "-") _vote.Fake[$"test{++i}"] = null;     // an eligible voter who has not voted
            }
            Announce($"[TEST] {who.Name} proposes {RiteName(rite)} with {i} simulated voter(s).");
            MarkDirty(state: true);
            ResolveVote(force: false);
            return _vote == null ? "The vote closed at once (see chat)." : $"Vote open: {i} simulated voter(s) + online contributors. `blot test vote timeout` ends it.";
        }

        private static string TestJob(Who who, string which, List<string> a)
        {
            if (JobRunning) return "A rite job is already running.";
            bool dry = a.Remove("dry");
            float radius = 64f;
            if (a.Count > 0 && a[0] == "zone") radius = 40f;
            else if (a.Count > 1 && a[0] == "radius" && float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var r)) radius = Mathf.Clamp(r, 1f, 5000f);
            var center = who.Position;
            // A test near yourself would be held back as "occupied": the test ignores players
            // nearby (the real rites wait for them). The config is never touched.
            Action<string> report = msg => Reply(who, "[test] " + msg);
            StartJob(which == "restock" ? RestockJob(radius, center, dry, report, ignoreOccupancy: true)
                                        : RegrowthJob(radius, center, dry, report, ignoreOccupancy: true));
            return $"{(which == "restock" ? "Restock" : "Regrowth")} {(dry ? "dry run" : "test")} started within {radius:0} m of you (players nearby are ignored in a test). The report follows in chat.";
        }

        private static string TestDiscord()
        {
            var p = "[TEST] ";
            Discord.Public(p + ":sparkles: **Odin's Insight** is upon the realm - XP x1.5 for 2 h of play.");
            Discord.Public(p + ":hourglass: **Odin's Insight** has faded.");
            Discord.Public(p + ":crystal_ball: The gods will accept a **Regrowth** rite (pool 812).");
            Discord.Public(p + ":ballot_box: **Alice** proposes **Restock** (pool 312). Online contributors have 2 min to vote.");
            Discord.Public(p + ":x: The **Restock** proposal failed (2 yes / 5 eligible). The pool is untouched.");
            Discord.Public(p + ":scroll: **Alice** performed **Restock** - vote 4/5 (250 spent, pool 62 left). Looted places refill.");
            Discord.Public(p + ":classical_building: Restock complete: 214 places refilled.");
            Discord.Public(p + ":herb: **Bob** performed **Regrowth** (750 spent, pool 30 left). The wild grows back.");
            Discord.Admin(p + ":hammer_and_wrench: **Alice** ran `blot points add 100`");
            return "Sent 8 public samples and 1 admin sample (prefixed [TEST]).";
        }
    }
}
