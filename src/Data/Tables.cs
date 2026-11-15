using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;

namespace Blot
{
    public class OfferingDef
    {
        public int Points { get; set; }
        // boss | lord : full value once per account, RepeatBossPoints after that
        // rare | item : always Points
        public string Kind { get; set; } = "item";
    }

    public class OfferingsTable
    {
        // 2 = the full list is in the file (0.3.1). 0/1 = an older file, upgraded on load.
        public int Version { get; set; }
        public int RepeatBossPoints { get; set; } = 1;
        // An unlisted item whose prefab starts with "Trophy". 0 = only listed items score.
        public int DefaultTrophyPoints { get; set; }
        public Dictionary<string, OfferingDef> Items { get; set; } = new Dictionary<string, OfferingDef>();
    }

    public class BlessingDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Key { get; set; } = "";         // a GlobalKeys world modifier
        public float Multiplier { get; set; }          // 0 = on/off modifier
        public float Minutes { get; set; } = 60;
        public string Effect { get; set; } = "";       // shown in game and on Discord
    }

    public class BlessingsTable
    {
        // Milestone N grants MilestoneOrder[(N-1) % count]; "@random" = one of RandomPool.
        public List<string> MilestoneOrder { get; set; } = new List<string>();
        public List<string> RandomPool { get; set; } = new List<string>();
        public List<BlessingDef> Blessings { get; set; } = new List<BlessingDef>();
    }

    // offerings.yaml and blessings.yaml in BepInEx/config/Blot/.
    //
    // SERVER ONLY. They are loaded when a world starts on this machine (dedicated server or a
    // world the player hosts) and never on a client that joins someone else's server: the
    // client only reports what burned, and the server scores it against its own list.
    //
    // Live: the server checks both files every second and reloads one a second after it was
    // saved. A file that doesn't parse is ignored and the last good table stays in use.
    internal static class Tables
    {
        public const int OfferingsVersion = 2;

        public static string Dir => Path.Combine(Paths.ConfigPath, "Blot");
        public static string OfferingsPath => Path.Combine(Dir, "offerings.yaml");
        public static string BlessingsPath => Path.Combine(Dir, "blessings.yaml");

        public static OfferingsTable Offerings = DefaultOfferings();
        public static BlessingsTable Blessings = DefaultBlessings();

        // Write time of the version in use, and of the newest one seen (reload once they match
        // for a full check, so a save in progress is never read).
        private static DateTime _offLoaded, _offSeen, _blessLoaded, _blessSeen;

        public class Message { public string Text; public bool Error; }

        // World start on the server: write missing files, upgrade old ones, load both.
        public static List<Message> LoadAll()
        {
            var msgs = new List<Message>();
            msgs.Add(ReloadOfferings());
            msgs.Add(ReloadBlessings());
            return msgs;
        }

        // Called every second while the server runs. Returns what was reloaded (usually nothing).
        public static List<Message> CheckForChanges()
        {
            List<Message> msgs = null;
            var o = WriteTime(OfferingsPath);
            if (o != _offLoaded)
            {
                if (o == _offSeen) (msgs = msgs ?? new List<Message>()).Add(ReloadOfferings());
                else _offSeen = o;
            }
            var b = WriteTime(BlessingsPath);
            if (b != _blessLoaded)
            {
                if (b == _blessSeen) (msgs = msgs ?? new List<Message>()).Add(ReloadBlessings());
                else _blessSeen = b;
            }
            return msgs;
        }

        // ------------------------------------------------------------ offerings.yaml

        public static Message ReloadOfferings()
        {
            var path = OfferingsPath;
            try
            {
                if (!File.Exists(path))
                {
                    Offerings = DefaultOfferings();
                    YamlIO.SaveText(path, RenderOfferings(Offerings));
                    return Ok($"offerings.yaml written with the default list ({Offerings.Items.Count} items).");
                }

                if (!YamlIO.TryLoad<OfferingsTable>(path, out var t, out var err))
                    return Fail($"offerings.yaml has a mistake and was NOT loaded - the previous list ({Offerings.Items.Count} items) stays in use. {err}");

                var notes = new List<string>();
                bool rewrite = false;
                if (t.Version < OfferingsVersion)
                {
                    // 0.3.0 and older listed only bosses, Lords and rare items, and every other
                    // trophy scored through defaultTrophyPoints. Write the full list instead.
                    int added = 0;
                    foreach (var kv in DefaultOfferings().Items)
                        if (!t.Items.ContainsKey(kv.Key)) { t.Items[kv.Key] = kv.Value; added++; }
                    if (t.DefaultTrophyPoints == 1) t.DefaultTrophyPoints = 0;
                    t.Version = OfferingsVersion;
                    notes.Add($"upgraded to the full list (+{added} items)");
                    rewrite = true;
                }
                Normalize(t, notes);
                Offerings = t;
                if (rewrite) YamlIO.SaveText(path, RenderOfferings(t));
                return Ok($"offerings.yaml loaded: {t.Items.Count} items" + (notes.Count > 0 ? " (" + string.Join("; ", notes) + ")" : "") + ".");
            }
            finally
            {
                _offLoaded = _offSeen = WriteTime(path);
            }
        }

        private static readonly string[] Kinds = { "boss", "lord", "rare", "item" };

        private static void Normalize(OfferingsTable t, List<string> notes)
        {
            if (t.Items == null) t.Items = new Dictionary<string, OfferingDef>();
            t.RepeatBossPoints = Math.Max(0, t.RepeatBossPoints);
            t.DefaultTrophyPoints = Math.Max(0, t.DefaultTrophyPoints);
            var clean = new Dictionary<string, OfferingDef>();
            foreach (var kv in t.Items)
            {
                var prefab = (kv.Key ?? "").Trim();
                if (prefab.Length == 0) continue;
                var def = kv.Value;
                if (def == null) { notes.Add($"{prefab} has no points - skipped"); continue; }
                def.Kind = (def.Kind ?? "").Trim().ToLowerInvariant();
                if (Array.IndexOf(Kinds, def.Kind) < 0)
                {
                    notes.Add($"{prefab}: unknown kind '{def.Kind}', using item");
                    def.Kind = "item";
                }
                def.Points = Math.Max(0, def.Points);
                clean[prefab] = def;
            }
            t.Items = clean;
        }

        // ------------------------------------------------------------ blessings.yaml

        public static Message ReloadBlessings()
        {
            var path = BlessingsPath;
            try
            {
                if (!File.Exists(path))
                {
                    Blessings = DefaultBlessings();
                    YamlIO.Save(path, Blessings, BlessingsHeader);
                    return Ok($"blessings.yaml written with the default blessings ({Blessings.Blessings.Count}).");
                }
                if (!YamlIO.TryLoad<BlessingsTable>(path, out var b, out var err))
                    return Fail($"blessings.yaml has a mistake and was NOT loaded - the previous blessings stay in use. {err}");
                if (b.Blessings == null || b.Blessings.Count == 0)
                    return Fail("blessings.yaml lists no blessings and was NOT loaded - the previous blessings stay in use.");
                if (b.MilestoneOrder == null) b.MilestoneOrder = new List<string>();
                if (b.RandomPool == null) b.RandomPool = new List<string>();
                Blessings = b;
                return Ok($"blessings.yaml loaded: {b.Blessings.Count} blessings.");
            }
            finally
            {
                _blessLoaded = _blessSeen = WriteTime(path);
            }
        }

        private const string BlessingsHeader =
            "# Blot blessings. key = a world modifier (GlobalKeys). multiplier 0 = on/off modifier.\n" +
            "# minutes count only while someone is online. milestoneOrder repeats; @random = one of randomPool.\n" +
            "# Live: save and the server uses it within a few seconds. Only the server's copy counts.\n";

        // ------------------------------------------------------------ lookups

        public static BlessingDef FindBlessing(string idOrName)
        {
            // Forgiving: case, spaces, underscores, apostrophes and the words "the"/"of" are
            // ignored ("truce_of_gods", "Truce of the Gods"); a unique prefix ("truce") is enough.
            var q = Squash(idOrName);
            if (q.Length == 0) return null;
            foreach (var b in Blessings.Blessings)
                if (Squash(b.Id) == q || Squash(b.Name) == q) return b;
            BlessingDef hit = null;
            foreach (var b in Blessings.Blessings)
            {
                if (!Squash(b.Id).StartsWith(q) && !Squash(b.Name).StartsWith(q)) continue;
                if (hit != null) return null;      // ambiguous
                hit = b;
            }
            return hit;
        }

        private static string Squash(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var words = s.ToLowerInvariant().Replace("'", "").Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            foreach (var w in words) if (w != "the" && w != "of") sb.Append(w);
            return sb.ToString();
        }

        private static DateTime WriteTime(string path)
        {
            try { return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue; }
            catch { return DateTime.MinValue; }
        }

        private static Message Ok(string text) => new Message { Text = text };
        private static Message Fail(string text) => new Message { Text = text, Error = true };

        // ------------------------------------------------------------ defaults

        private class DefaultItem
        {
            public string Prefab, Kind, Section;
            public int Points;
        }

        private const string SecBoss = "Bosses, by biome - full value the first time an account offers one";
        private const string SecLord = "Biome Lords (the BiomeLords mod) - half the boss of their biome";
        private const string SecRare = "Rare trophies and items - every copy";
        private const string SecTrophy = "Creature trophies - every copy";
        private const string SecOwn = "Your own additions";

        private static readonly string[] Sections = { SecBoss, SecLord, SecRare, SecTrophy };

        private static List<DefaultItem> _defaults;

        private static List<DefaultItem> DefaultItems()
        {
            if (_defaults != null) return _defaults;
            var l = new List<DefaultItem>();
            void Add(string section, string prefab, int points, string kind) =>
                l.Add(new DefaultItem { Section = section, Prefab = prefab, Points = points, Kind = kind });

            // Bosses by biome - Eikthyr least, the Deep North boss most (owner decision).
            Add(SecBoss, "TrophyEikthyr", 10, "boss");
            Add(SecBoss, "TrophyTheElder", 20, "boss");
            Add(SecBoss, "TrophyBonemass", 35, "boss");
            Add(SecBoss, "TrophyDragonQueen", 50, "boss");
            Add(SecBoss, "TrophyGoblinKing", 70, "boss");
            Add(SecBoss, "TrophySeekerQueen", 95, "boss");
            Add(SecBoss, "TrophyFader", 125, "boss");
            Add(SecBoss, "CrownJewel", 160, "boss");          // FrozenKing has no trophy (asset research)
            // Biome Lords - half the boss of the same biome.
            Add(SecLord, "TrophyNeckLord", 5, "lord");
            Add(SecLord, "TrophyGreydwarfShamanLord", 10, "lord");
            Add(SecLord, "TrophyDraugrEliteLord", 18, "lord");
            Add(SecLord, "TrophyFenringLord", 25, "lord");
            Add(SecLord, "TrophyLoxLord", 35, "lord");
            Add(SecLord, "TrophySeekerLord", 48, "lord");
            Add(SecLord, "TrophyFallerValkyrieLord", 63, "lord");
            Add(SecLord, "TrophyGammeltrollLord", 80, "lord");
            // Rare trophies.
            foreach (var rare in new[] { "TrophySkeletonHildir", "TrophyCultist_Hildir", "TrophyGoblinBruteBrosBrute",
                                         "TrophyGoblinBruteBrosShaman", "TrophyJotunWarrior", "TrophyJotunWitch" })
                Add(SecRare, rare, 5, "rare");
            Add(SecRare, "DragonEgg", 15, "item");
            // Every other Trophy* prefab in the game (asset research, docs/research), 1 point each.
            foreach (var t in new[] {
                "TrophyAbomination", "TrophyAsksvin", "TrophyBarka", "TrophyBjorn", "TrophyBjornUndead",
                "TrophyBlob", "TrophyBlob_Frost", "TrophyBlob_Lava", "TrophyBlob_Morkhalla", "TrophyBoar",
                "TrophyBonemawSerpent", "TrophyCharredArcher", "TrophyCharredMage", "TrophyCharredMelee",
                "TrophyCultist", "TrophyDeathsquito", "TrophyDeer", "TrophyDeerWhite", "TrophyDraugr",
                "TrophyDraugrElite", "TrophyDraugrFem", "TrophyDvergr", "TrophyElaking", "TrophyFallenValkyrie",
                "TrophyFenring", "TrophyForestTroll", "TrophyFrostTroll", "TrophyGhost", "TrophyGjall",
                "TrophyGoblin", "TrophyGoblinBrute", "TrophyGoblinShaman", "TrophyGreydwarf",
                "TrophyGreydwarfBrute", "TrophyGreydwarfShaman", "TrophyGrowth", "TrophyHare",
                "TrophyHatchling", "TrophyKvastur", "TrophyLeech", "TrophyLox", "TrophyMole", "TrophyMoose",
                "TrophyMorgen", "TrophyNeck", "TrophySGolem", "TrophySeal", "TrophySeeker",
                "TrophySeekerBrute", "TrophySerpent", "TrophySkeleton", "TrophySkeletonPoison",
                "TrophySurtling", "TrophyTick", "TrophyUlv", "TrophyVolture", "TrophyWolf", "TrophyWraith",
                "TrophyWrithan" })
                Add(SecTrophy, t, 1, "item");
            return _defaults = l;
        }

        private static OfferingsTable DefaultOfferings()
        {
            var t = new OfferingsTable { Version = OfferingsVersion, RepeatBossPoints = 1, DefaultTrophyPoints = 0 };
            foreach (var d in DefaultItems())
                t.Items[d.Prefab] = new OfferingDef { Points = d.Points, Kind = d.Kind };
            return t;
        }

        // The file is written by hand (not by the serializer) so it can carry comments and one
        // line per item.
        private static string RenderOfferings(OfferingsTable t)
        {
            var sb = new StringBuilder();
            sb.Append(
                "# Blot offerings - everything that scores at the Obliterator, and how many points.\n" +
                "#\n" +
                "# LIVE: save this file and the server uses it within a few seconds - no restart, no command.\n" +
                "# If the file has a mistake, the server keeps the last good list and says why in its log\n" +
                "# (BepInEx/LogOutput.log), in `blot log` and on the admin Discord channel.\n" +
                "#\n" +
                "# Only the SERVER's copy counts. On a dedicated server, players' own copies are ignored;\n" +
                "# a player's copy is only used for worlds that player hosts.\n" +
                "#\n" +
                "# One line per item:   PrefabName: { points: N, kind: K }\n" +
                "#   kind: boss | lord   full value the first time an account offers it, repeatBossPoints after that\n" +
                "#         rare | item   the points every time\n" +
                "# Add a line to make an item an offering. Delete its line (or set points: 0) to stop it scoring.\n" +
                "# PrefabName is the game's internal name (TrophyBoar, not \"Boar Trophy\").\n" +
                "# Anything not listed scores 0. Delete this file to get the default list back.\n" +
                "\n" +
                "version: " + OfferingsVersion + "\n" +
                "\n" +
                "# Points for a boss or Lord offering after the account's first one.\n" +
                "repeatBossPoints: " + t.RepeatBossPoints + "\n" +
                "\n" +
                "# Points for an UNLISTED item whose prefab name starts with \"Trophy\" (from other mods).\n" +
                "# 0 = only the items listed below score.\n" +
                "defaultTrophyPoints: " + t.DefaultTrophyPoints + "\n" +
                "\n" +
                "items:\n");

            var known = new HashSet<string>(DefaultItems().Select(d => d.Prefab));
            int width = Math.Max(28, t.Items.Keys.Select(k => Key(k).Length + 1).DefaultIfEmpty(0).Max());
            bool first = true;
            void Section(string title, IEnumerable<string> prefabs)
            {
                var list = prefabs.Where(t.Items.ContainsKey).ToList();
                if (list.Count == 0) return;
                if (!first) sb.Append("\n");
                first = false;
                sb.Append("  # ").Append(title).Append("\n");
                foreach (var p in list)
                {
                    var d = t.Items[p];
                    sb.Append("  ").Append((Key(p) + ":").PadRight(width))
                      .Append(" { points: ").Append(d.Points.ToString().PadLeft(3))
                      .Append(", kind: ").Append(d.Kind).Append(" }\n");
                }
            }
            foreach (var s in Sections)
                Section(s, DefaultItems().Where(d => d.Section == s).Select(d => d.Prefab));
            Section(SecOwn, t.Items.Keys.Where(k => !known.Contains(k)).OrderBy(k => k, StringComparer.Ordinal));
            if (t.Items.Count == 0) sb.Append("  {}\n");
            return sb.ToString();
        }

        private static readonly Regex PlainKey = new Regex("^[A-Za-z0-9_][A-Za-z0-9_.()-]*$");

        private static string Key(string prefab) =>
            PlainKey.IsMatch(prefab) ? prefab : "'" + prefab.Replace("'", "''") + "'";

        private static BlessingsTable DefaultBlessings()
        {
            var t = new BlessingsTable
            {
                MilestoneOrder = new List<string> { "odins_insight", "freyrs_bounty", "@random" },
                RandomPool = new List<string> { "bifrost_hour", "valkyries_grace", "mercy_of_hel", "pack_mule", "feast_of_valhalla", "truce_of_the_gods" },
            };
            void Add(string id, string name, string key, float mult, float minutes, string effect) =>
                t.Blessings.Add(new BlessingDef { Id = id, Name = name, Key = key, Multiplier = mult, Minutes = minutes, Effect = effect });

            Add("odins_insight", "Odin's Insight", "SkillGainRate", 1.5f, 120, "XP x1.5");
            Add("freyrs_bounty", "Freyr's Bounty", "ResourceRate", 1.5f, 120, "Drops x1.5");
            Add("bifrost_hour", "Bifrost Hour", "TeleportAll", 0f, 30, "Ore and metal pass through portals");
            Add("valkyries_grace", "Valkyrie's Grace", "DeathKeepEquip", 0f, 60, "Keep equipped gear on death");
            Add("mercy_of_hel", "Mercy of Hel", "SkillReductionRate", 0.5f, 120, "Death skill loss x0.5");
            Add("pack_mule", "Pack-Mule", "CarryWeightRate", 1.5f, 60, "Carry weight x1.5");
            // FoodRate scales how fast food DRAINS (Player.cs: m_foodUpdateTimer += dt * m_foodRate),
            // so "lasts x1.5" is a rate of 1/1.5.
            Add("feast_of_valhalla", "Feast of Valhalla", "FoodRate", 0.67f, 120, "Food lasts x1.5");
            Add("truce_of_the_gods", "Truce of the Gods", "PassiveMobs", 0f, 20, "Monsters do not attack");
            return t;
        }
    }
}
