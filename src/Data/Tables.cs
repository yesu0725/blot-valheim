using System.Collections.Generic;
using System.IO;
using BepInEx;

namespace Blot
{
    public class OfferingDef
    {
        public int Points { get; set; }
        // boss | lord : full value once per account, 1 point after that
        // rare | item : always Points
        public string Kind { get; set; } = "item";
    }

    public class OfferingsTable
    {
        // Any Trophy* not listed below.
        public int DefaultTrophyPoints { get; set; } = 1;
        public int RepeatBossPoints { get; set; } = 1;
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

    // offerings.yaml and blessings.yaml in BepInEx/config/Blot/. Written with defaults on
    // first start; edit and run `blot reload`.
    internal static class Tables
    {
        public static string Dir => Path.Combine(Paths.ConfigPath, "Blot");
        public static string OfferingsPath => Path.Combine(Dir, "offerings.yaml");
        public static string BlessingsPath => Path.Combine(Dir, "blessings.yaml");

        public static OfferingsTable Offerings = DefaultOfferings();
        public static BlessingsTable Blessings = DefaultBlessings();

        public static void EnsureDefaults()
        {
            if (!File.Exists(OfferingsPath))
                YamlIO.Save(OfferingsPath, DefaultOfferings(),
                    "# Blot offering points. kind: boss|lord = full value once per account (then repeatBossPoints),\n" +
                    "# rare|item = always. Any Trophy* not listed scores defaultTrophyPoints. Unlisted items score 0.\n");
            if (!File.Exists(BlessingsPath))
                YamlIO.Save(BlessingsPath, DefaultBlessings(),
                    "# Blot blessings. key = a world modifier (GlobalKeys). multiplier 0 = on/off modifier.\n" +
                    "# minutes count only while someone is online. milestoneOrder repeats; @random = one of randomPool.\n");
            Reload();
        }

        public static void Reload()
        {
            var o = YamlIO.Load<OfferingsTable>(OfferingsPath);
            Offerings = o.Items.Count > 0 ? o : DefaultOfferings();
            var b = YamlIO.Load<BlessingsTable>(BlessingsPath);
            Blessings = b.Blessings.Count > 0 ? b : DefaultBlessings();
        }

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
            var words = s.ToLowerInvariant().Replace("'", "").Split(new[] { ' ', '_', '-' }, System.StringSplitOptions.RemoveEmptyEntries);
            var sb = new System.Text.StringBuilder();
            foreach (var w in words) if (w != "the" && w != "of") sb.Append(w);
            return sb.ToString();
        }

        private static OfferingsTable DefaultOfferings()
        {
            var t = new OfferingsTable();
            void Add(string prefab, int points, string kind) => t.Items[prefab] = new OfferingDef { Points = points, Kind = kind };

            // Bosses by biome - Eikthyr least, the Deep North boss most (owner decision).
            Add("TrophyEikthyr", 10, "boss");
            Add("TrophyTheElder", 20, "boss");
            Add("TrophyBonemass", 35, "boss");
            Add("TrophyDragonQueen", 50, "boss");
            Add("TrophyGoblinKing", 70, "boss");
            Add("TrophySeekerQueen", 95, "boss");
            Add("TrophyFader", 125, "boss");
            Add("CrownJewel", 160, "boss");          // FrozenKing has no trophy (asset research)
            // Biome Lords - half the boss of the same biome.
            Add("TrophyNeckLord", 5, "lord");
            Add("TrophyGreydwarfShamanLord", 10, "lord");
            Add("TrophyDraugrEliteLord", 18, "lord");
            Add("TrophyFenringLord", 25, "lord");
            Add("TrophyLoxLord", 35, "lord");
            Add("TrophySeekerLord", 48, "lord");
            Add("TrophyFallerValkyrieLord", 63, "lord");
            Add("TrophyGammeltrollLord", 80, "lord");
            // Rare trophies.
            foreach (var rare in new[] { "TrophySkeletonHildir", "TrophyCultist_Hildir", "TrophyGoblinBruteBrosBrute",
                                         "TrophyGoblinBruteBrosShaman", "TrophyJotunWarrior", "TrophyJotunWitch" })
                Add(rare, 5, "rare");
            Add("DragonEgg", 15, "item");
            return t;
        }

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
