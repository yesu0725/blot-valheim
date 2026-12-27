using System.Collections.Generic;
using YamlDotNet.Serialization;

namespace Blot
{
    // Server data, one folder per world id: BepInEx/config/Blot/<worldUid>/.

    public class BlotState
    {
        public int Pool { get; set; }
        public int Offered { get; set; }               // every point ever offered in this world
        public int MilestonesGranted { get; set; }
        public List<ActiveBlessing> Blessings { get; set; } = new List<ActiveBlessing>();
        public List<string> RitesAnnouncedReady { get; set; } = new List<string>();
        public List<string> RitesPerformed { get; set; } = new List<string>();   // for the blot_rite_* keys
        public List<string> Log { get; set; } = new List<string>();

        // Left by 0.2.x (the finishers' permanent blessing and combat difficulty, removed in
        // 0.3.0). Read once at boot so their world modifiers can be rolled back, then cleared.
        public ActiveBlessing Permanent { get; set; }
        public string Difficulty { get; set; } = "";
        public List<string> DifficultyOriginal { get; set; }
    }

    public class ActiveBlessing
    {
        public string Id { get; set; } = "";
        public double SecondsLeft { get; set; }
        public string Key { get; set; } = "";          // GlobalKeys name, lower case
        public bool HadOriginal { get; set; }          // the key was set before the blessing
        public string Original { get; set; } = "";     // its value then ("" for flag keys)
    }

    // rites.yaml: what paid rites still have to do (ServerRiteStore.cs).
    public class RitesDoc
    {
        public List<RiteRecord> Rites { get; set; } = new List<RiteRecord>();
    }

    public class RiteRecord
    {
        public int Id { get; set; }                    // the world's blot_epoch when it started
        public string Rite { get; set; } = "";
        public long World { get; set; }
        public double SecondsLeft { get; set; }         // waiting time left; counts only while running
        public List<string> Targets { get; set; } = new List<string>();   // "x,y" zone or "location,x,y,z"
        [YamlIgnore]
        public List<Vector2s> Unmarked { get; } = new List<Vector2s>();   // no zone controller: this run only
    }

    public class ContributionsDoc
    {
        public Dictionary<string, AccountContribution> Accounts { get; set; } = new Dictionary<string, AccountContribution>();
    }

    public class AccountContribution
    {
        public string Name { get; set; } = "";
        [YamlMember(Alias = "allTime")]
        public int Total { get; set; }                  // points this account has offered, ever
        public string CapDay { get; set; } = "";        // yyyy-MM-dd of CapUsed
        public int CapUsed { get; set; }
        public List<string> FullOfferings { get; set; } = new List<string>();   // boss/Lord items already scored at full value
    }
}
