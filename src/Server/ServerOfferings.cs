using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Blot
{
    // Scoring (docs/02-offerings-and-scoring.md): the Obliterator's owner reports what
    // burned; the server checks it, scores it against offerings.yaml and the daily cap,
    // and credits the account that pulled the lever.
    internal static partial class BlotServer
    {
        public class ScoreLine
        {
            public string Prefab;
            public int Stack;
            public int Points;
            public string Why = "";
        }

        public static string CapDay()
        {
            var now = DateTime.Now.AddHours(-Mathf.Clamp(BlotConfig.DailyCapResetHour.Value, 0, 23));
            return now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static void OnOffering(long sender, ZPackage pkg)
        {
            if (!Active) return;
            var zdoId = pkg.ReadZDOID();
            long pullerUid = pkg.ReadLong();
            int n = pkg.ReadInt();
            var items = new List<KeyValuePair<string, int>>();
            var flags = new List<int>();
            for (int i = 0; i < n && i < 200; i++)
            {
                items.Add(new KeyValuePair<string, int>(pkg.ReadString(), pkg.ReadInt()));
                flags.Add(pkg.ReadInt());
            }

            // The reporter must own the Obliterator; the puller must be standing at it.
            var zdo = ZDOMan.instance.GetZDO(zdoId);
            if (zdo == null) return;
            var prefabGo = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(zdo.GetPrefab()) : null;
            if (prefabGo == null || prefabGo.GetComponent<Incinerator>() == null)
            {
                BlotPlugin.Log.LogWarning($"Offering report for a non-Obliterator object from {sender} - ignored.");
                return;
            }
            var reporter = Accounts.FromSender(sender);
            if (reporter == null || zdo.GetOwner() != sender)
            {
                BlotPlugin.Log.LogWarning($"Offering report from {sender}, who does not own that Obliterator - ignored.");
                return;
            }
            var puller = Accounts.FromSender(pullerUid);
            if (puller == null || string.IsNullOrEmpty(puller.Account)) return;
            if (Vector3.Distance(puller.Position, zdo.GetPosition()) > 15f)
            {
                BlotPlugin.Log.LogWarning($"Offering by {puller.Name} who is not at the Obliterator - ignored.");
                return;
            }

            var lines = Score(puller.Account, puller.Name, items, flags, apply: true);
            int total = 0;
            foreach (var l in lines) total += l.Points;
            ReportOffering(puller, lines, total);
        }

        // Scores a list of burned stacks for an account. apply = false is a dry run.
        public static List<ScoreLine> Score(string account, string name, List<KeyValuePair<string, int>> items, List<int> flags, bool apply)
        {
            var result = new List<ScoreLine>();
            var c = GetContribution(account, name, apply);
            if (c == null) c = new AccountContribution();
            var day = CapDay();
            int capUsed = c.CapDay == day ? c.CapUsed : 0;
            int cap = BlotConfig.DailyCapEnabled.Value ? BlotConfig.DailyCapPoints.Value : int.MaxValue;
            var fullThisCall = new HashSet<string>();

            for (int i = 0; i < items.Count; i++)
            {
                var prefab = items[i].Key;
                int stack = Mathf.Clamp(items[i].Value, 1, 9999);    // reported by a client: keep it sane
                int f = i < flags.Count ? flags[i] : 0;
                var line = new ScoreLine { Prefab = prefab, Stack = stack };
                result.Add(line);

                if ((f & 1) != 0) { line.Why = "cheated"; continue; }
                if ((f & 4) != 0) { line.Why = "donation item"; continue; }

                bool capExempt = false;
                int points;
                if (Tables.Offerings.Items.TryGetValue(prefab, out var def))
                {
                    if (def.Kind == "boss" || def.Kind == "lord")
                    {
                        // Full value once per account; every other copy scores the repeat value.
                        bool fresh = !c.FullOfferings.Contains(prefab) && !fullThisCall.Contains(prefab);
                        points = fresh ? def.Points + (stack - 1) * Tables.Offerings.RepeatBossPoints
                                       : stack * Tables.Offerings.RepeatBossPoints;
                        if (fresh) fullThisCall.Add(prefab);
                        capExempt = fresh && !BlotConfig.DailyCapIncludesBossOfferings.Value;
                        line.Why = fresh ? def.Kind : def.Kind + " (repeat)";
                    }
                    else
                    {
                        points = (int)Math.Min(int.MaxValue / 1000, (long)def.Points * stack);
                        line.Why = def.Kind;
                    }
                }
                else if (Tables.Offerings.DefaultTrophyPoints > 0 && prefab.StartsWith("Trophy", StringComparison.Ordinal))
                {
                    points = (int)Math.Min(int.MaxValue / 1000, (long)Tables.Offerings.DefaultTrophyPoints * stack);
                    line.Why = "trophy";
                }
                else { line.Why = "not an offering"; continue; }

                if (!capExempt && cap != int.MaxValue)
                {
                    int room = Math.Max(0, cap - capUsed);
                    if (points > room) { line.Why += $" (cap: {room}/{points})"; points = room; }
                    capUsed += points;
                }
                line.Points = points;
            }

            if (apply)
            {
                int total = 0;
                foreach (var l in result) total += l.Points;
                foreach (var p in fullThisCall) c.FullOfferings.Add(p);
                c.CapDay = day;
                c.CapUsed = capUsed;
                if (total > 0)
                {
                    c.Total += total;
                    int before = State.Offered;
                    State.Pool += total;
                    State.Offered += total;
                    CheckMilestones(before, State.Offered);     // ServerBlessings.cs
                    CheckRitesReady();                          // ServerRites.cs
                }
                MarkDirty(state: true);
            }
            return result;
        }

        private static void ReportOffering(Who puller, List<ScoreLine> lines, int total)
        {
            int capped = 0;
            foreach (var l in lines) if (l.Why.Contains("(cap:")) capped++;
            string msg;
            if (total > 0)
                msg = $"The gods accept your offering: +{total} (pool {State.Pool})";
            else if (capped > 0)
                msg = "The gods are sated today. 0 points counted.";
            else
                msg = "The gods ignore this offering.";
            if (capped > 0 && total > 0) msg += " - some of it over today's limit";
            Net.NoticeTo(puller.Uid, msg);
            BlotPlugin.Log.LogInfo($"Offering by {puller.Name} ({puller.Account}): +{total} -> pool {State.Pool}, offered {State.Offered}. "
                + string.Join(", ", lines.ConvertAll(l => $"{l.Prefab}x{l.Stack}={l.Points}{(l.Why.Length > 0 ? " " + l.Why : "")}")));
        }
    }
}
