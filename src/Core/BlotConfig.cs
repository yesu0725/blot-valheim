using BepInEx.Configuration;

namespace Blot
{
    // BepInEx/config/com.taeguk.valheim.blot.cfg. The server's values are authoritative:
    // everything a client needs to show or apply arrives in Blot_State / Blot_Penalty.
    internal static class BlotConfig
    {
        // Rites
        public static ConfigEntry<int> RestockCost, RegrowthCost;
        public static ConfigEntry<string> RestockGate, RegrowthGate;
        public static ConfigEntry<int> RiteMinContribution;
        public static ConfigEntry<bool> RiteVote;
        public static ConfigEntry<int> RiteVoteSeconds, RiteVoteCooldownMinutes;
        public static ConfigEntry<string> RestockSkipLocations, RegrowthProtectPrefabs;
        public static ConfigEntry<float> OccupiedRadius;
        public static ConfigEntry<int> MaxZdoOpsPerFrame;

        // Offerings
        public static ConfigEntry<bool> DailyCapEnabled, DailyCapIncludesBossOfferings;
        public static ConfigEntry<int> DailyCapPoints, DailyCapResetHour;

        // Blessings
        public static ConfigEntry<int> MilestoneEvery;
        public static ConfigEntry<bool> OnlineOnlyTimers;

        // Discord
        public static ConfigEntry<string> DiscordWebhookUrl, DiscordWebhookUrlAdmin;
        public static ConfigEntry<bool> PreferServerGuard;

        public static void Bind(ConfigFile c)
        {
            RestockCost = c.Bind("Rites", "restockCost", 250, "Pool points Restock costs. Performing a rite spends its cost; the rest of the pool stays.");
            RestockGate = c.Bind("Rites", "restockGate", "defeated_gdking", "World key that must be set for Restock (The Elder).");
            RegrowthCost = c.Bind("Rites", "regrowthCost", 750, "Pool points Regrowth costs.");
            RegrowthGate = c.Bind("Rites", "regrowthGate", "defeated_goblinking", "World key that must be set for Regrowth (Yagluth).");
            RiteMinContribution = c.Bind("Rites", "riteMinContribution", 10, "Points an account must have offered (in total) to propose or vote on a rite.");
            RiteVote = c.Bind("Rites", "riteVote", true, "A rite proposal needs yes from more than half of the online contributors.");
            RiteVoteSeconds = c.Bind("Rites", "riteVoteSeconds", 120, "How long a rite vote stays open.");
            RiteVoteCooldownMinutes = c.Bind("Rites", "riteVoteCooldownMinutes", 10, "A proposer whose vote failed waits this long to propose again.");
            RestockSkipLocations = c.Bind("Rites", "restockSkipLocations",
                "StartTemple,Vendor_BlackForest,Hildir_camp,BogWitch_Camp,Hildir_crypt,Hildir_cave,Hildir_plainsfortress",
                "Location prefabs Restock never touches (comma separated).");
            RegrowthProtectPrefabs = c.Bind("Rites", "regrowthProtectPrefabs", "Player_tombstone",
                "Extra prefabs that protect their zone from Regrowth, besides anything a player built and tamed creatures.");
            OccupiedRadius = c.Bind("Rites", "occupiedRadius", 300f, "A location or zone within this many metres of a player is left for later.");
            MaxZdoOpsPerFrame = c.Bind("Rites", "maxZdoOpsPerFrame", 500, "World objects Restock/Regrowth process per frame.");

            DailyCapEnabled = c.Bind("Offerings", "dailyCapEnabled", true, "Anti-farm cap per account and day.");
            DailyCapPoints = c.Bind("Offerings", "dailyCapPoints", 200, "Points an account can score per day.");
            DailyCapResetHour = c.Bind("Offerings", "dailyCapResetHour", 0, "Server-local hour the day rolls over.");
            DailyCapIncludesBossOfferings = c.Bind("Offerings", "dailyCapIncludesBossOfferings", false, "Count boss/Lord full-value offerings against the cap.");

            MilestoneEvery = c.Bind("Blessings", "milestoneEvery", 150, "A blessing is granted each time the realm's total offered points cross a multiple of this.");
            OnlineOnlyTimers = c.Bind("Blessings", "onlineOnlyTimers", true, "Blessing timers count down only while someone is online.");

            DiscordWebhookUrl = c.Bind("Discord", "discordWebhookUrl", "", "Public webhook (used when ServerGuard 2.2 is not present).");
            DiscordWebhookUrlAdmin = c.Bind("Discord", "discordWebhookUrlAdmin", "", "Admin webhook (falls back to the public one).");
            PreferServerGuard = c.Bind("Discord", "preferServerGuard", true, "Post through ServerGuard's webhooks when ServerGuard 2.2 is loaded.");
        }
    }
}
