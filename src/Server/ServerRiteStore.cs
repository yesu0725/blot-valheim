using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Blot
{
    // Paid rites survive a restart (docs/05-restock-and-regrowth.md, "Restarts and crashes").
    //
    // rites.yaml lists what a rite set out to do. It never records "done": whether a place is
    // done is read from the WORLD, so our file and the world save can never disagree after a
    // crash. Three marks live in the world save:
    //   global key blot_epoch <id>   the world holds the marks of rite <id>. Lower = the world
    //                                rolled back to before the rite started: all of it is pending.
    //   blot_restock on a location   refilled by rite <id> or a later one: never refill again.
    //   blot_regrow on a _ZoneCtrl   this generation of the zone still waits for rite <id>.
    //                                Regrowth deletes the object, so a zone without the mark is
    //                                done. Only positive evidence lets Blot delete a zone.
    internal static partial class BlotServer
    {
        private const string EpochKey = "blot_epoch";
        private static readonly int RestockMark = "blot_restock".GetStableHashCode();
        private static readonly int RegrowMark = "blot_regrow".GetStableHashCode();
        private const float RestockWaitSeconds = 3600f, RegrowthWaitSeconds = 1800f;
        private const float ResumeDelaySeconds = 60f;    // players reconnect first

        private static RitesDoc _rites = new RitesDoc();
        private static bool _resumed;
        private static float _readySeconds;
        private static int _session;                       // a new world stops the old world's jobs

        // World saves, so a finished rite is forgotten only once the world holds its result.
        private static int _savesStarted;
        private static volatile int _savesDone;
        [ThreadStatic] private static bool _inWorldSave;
        private static readonly Dictionary<int, int> _finishedAtSave = new Dictionary<int, int>();

        public static bool RitesReady => _resumed;

        private static void LoadRites()
        {
            _session++;
            _resumed = false;
            _readySeconds = 0f;
            _finishedAtSave.Clear();
            _rites = YamlIO.Load<RitesDoc>(P("rites.yaml"));     // unreadable: kept as .broken, starts empty
        }

        private static void SaveRites()
        {
            if (!string.IsNullOrEmpty(DataDir)) YamlIO.Save(P("rites.yaml"), _rites);
        }

        private static long WorldEpoch()
        {
            var zs = ZoneSystem.instance;
            return zs != null && zs.GetGlobalKey(EpochKey, out string v) && long.TryParse(v, out var n) ? n : 0L;
        }

        private static void RaiseEpoch(int id)
        {
            if (WorldEpoch() < id) ServerSetKey(EpochKey + " " + id.ToString(CultureInfo.InvariantCulture));
        }

        private static void TickRites(float secs)
        {
            if (!_resumed)
            {
                if (ZoneSystem.instance == null || !ZoneSystem.instance.LocationsGenerated
                    || ZNetScene.instance == null || ZDOMan.instance == null) return;
                _readySeconds += secs;
                if (_readySeconds < 5f) return;
                _resumed = true;
                try { ResumeRites(); }
                catch (Exception ex) { BlotPlugin.Log.LogError($"Could not resume the stored rites: {ex}"); }
                MarkDirty(state: true);
                return;
            }
            int done = _savesDone;
            var gone = _finishedAtSave.Where(kv => done > kv.Value).Select(kv => kv.Key).ToList();
            if (gone.Count == 0) return;
            foreach (var id in gone) _finishedAtSave.Remove(id);
            _rites.Rites.RemoveAll(r => gone.Contains(r.Id));
            SaveRites();
        }

        // ------------------------------------------------------------ a new rite

        // Writes down what was paid for and marks the world, all in one frame.
        private static RiteRecord BeginRite(Rite rite)
        {
            var rec = new RiteRecord
            {
                Id = (int)Math.Max(WorldEpoch(), _rites.Rites.Count == 0 ? 0 : _rites.Rites.Max(r => r.Id)) + 1,
                Rite = rite.ToString(),
                World = WorldUid,
                SecondsLeft = rite == Rite.Restock ? RestockWaitSeconds : RegrowthWaitSeconds,
            };
            var zs = ZoneSystem.instance;
            var index = IndexByZone();
            if (rite == Rite.Restock)
            {
                int proxyHash = ProxyHash();
                foreach (var z in index.Values.SelectMany(l => l).Where(z => z.GetPrefab() == proxyHash))
                {
                    var p = z.GetPosition();
                    rec.Targets.Add(string.Join(",", z.GetInt(ZDOVars.s_location).ToString(CultureInfo.InvariantCulture), F(p.x), F(p.y), F(p.z)));
                }
            }
            else
            {
                var keep = ZonesWithPlayerPresence(index);
                foreach (var zone in zs.m_generatedZones)
                {
                    if (keep.Contains(zone)) continue;
                    if (MarkZone(zone, index, rec.Id)) rec.Targets.Add(ZoneText(zone));
                    else rec.Unmarked.Add(zone);
                }
                if (rec.Unmarked.Count > 0)
                    BlotPlugin.Log.LogWarning($"Regrowth: {rec.Unmarked.Count} zone(s) have no zone controller and would not survive a restart.");
            }
            RaiseEpoch(rec.Id);
            _rites.Rites.Add(rec);
            SaveRites();          // before the pool is saved: a crash between the two favours the players
            SaveAll();
            return rec;
        }

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);
        private static string ZoneText(Vector2s z) => z.x.ToString(CultureInfo.InvariantCulture) + "," + z.y.ToString(CultureInfo.InvariantCulture);

        private static bool TryZone(string s, out Vector2s zone)
        {
            zone = default;
            var a = (s ?? "").Split(',');
            if (a.Length != 2 || !short.TryParse(a[0], out var x) || !short.TryParse(a[1], out var y)) return false;
            zone = new Vector2s(x, y);
            return true;
        }

        private static int ProxyHash()
        {
            var p = ZoneSystem.instance.m_locationProxyPrefab;
            return (p != null ? PrefabName(p) : "LocationProxy").GetStableHashCode();
        }

        // The zone controller is the one object every generated zone has.
        private static IEnumerable<ZDO> ZoneControllers(Vector2s zone, Dictionary<Vector2s, List<ZDO>> index)
        {
            var p = ZoneSystem.instance.m_zoneCtrlPrefab;
            int hash = (p != null ? PrefabName(p) : "_ZoneCtrl").GetStableHashCode();
            return index.TryGetValue(zone, out var list)
                ? list.Where(z => z.IsValid() && z.GetPrefab() == hash)
                : Enumerable.Empty<ZDO>();
        }

        private static bool MarkZone(Vector2s zone, Dictionary<Vector2s, List<ZDO>> index, int id)
        {
            bool any = false;
            foreach (var z in ZoneControllers(zone, index))
            {
                any = true;
                if (z.GetLong(RegrowMark) != id) z.Set(RegrowMark, (long)id);
            }
            return any;
        }

        // ------------------------------------------------------------ after a restart

        // Drops what the world shows as done and starts a job for the rest. Every safety rule
        // is checked again by the job itself.
        private static void ResumeRites()
        {
            if (_rites.Rites == null) _rites.Rites = new List<RiteRecord>();
            if (_rites.Rites.Count == 0) return;
            long epoch = WorldEpoch();          // read before any rite raises it again
            var index = IndexByZone();
            var keepRites = new List<RiteRecord>();
            foreach (var rec in _rites.Rites.Where(r => r != null).OrderBy(r => r.Id))
            {
                if (rec.Targets == null) rec.Targets = new List<string>();
                if (rec.World != WorldUid || !TryParseRite(rec.Rite, out var rite))
                {
                    BlotPlugin.Log.LogWarning($"Stored rite {rec.Id} ({rec.Rite}) belongs to another world or is unknown: dropped.");
                    continue;
                }
                bool rolledBack = epoch < rec.Id;
                int stored = rec.Targets.Count;
                if (rite == Rite.Restock) ResolveRestock(rec, index);
                else ResolveRegrowth(rec, index, rolledBack);
                if (rec.Targets.Count == 0)
                {
                    BlotPlugin.Log.LogInfo($"Stored {rec.Rite} rite {rec.Id}: the world shows nothing left to do.");
                    continue;
                }
                keepRites.Add(rec);
                BlotPlugin.Log.LogInfo($"Resuming {rec.Rite} rite {rec.Id}: {rec.Targets.Count} of {stored} target(s) left{(rolledBack ? " (the world is older than the rite)" : "")}; starting in {ResumeDelaySeconds:0} s.");
                AddLog($"{rec.Rite} resumed after a restart ({rec.Targets.Count} left)");
                RaiseEpoch(rec.Id);
                StartJob(Resumed(rec, rite));
            }
            _rites.Rites = keepRites;
            SaveRites();
        }

        private static IEnumerator<object> Resumed(RiteRecord rec, Rite rite)
        {
            JobStatus = $"{rite}: resuming after a restart";
            yield return new WaitForSeconds(ResumeDelaySeconds);
            var job = rite == Rite.Restock
                ? RestockJob(0f, Vector3.zero, false, rec: rec, resumed: true)
                : RegrowthJob(0f, Vector3.zero, false, rec: rec, resumed: true);
            while (job.MoveNext()) yield return (object)job.Current;
        }

        private static void ResolveRestock(RiteRecord rec, Dictionary<Vector2s, List<ZDO>> index)
        {
            var left = new List<string>();
            int unknown = 0, missing = 0;
            foreach (var t in rec.Targets)
            {
                var proxy = FindProxy(t, index, out int hash);
                var loc = ZoneSystem.instance.GetLocation(hash);
                if (loc == null || !loc.m_prefab.IsValid) { unknown++; continue; }
                if (proxy == null) { missing++; continue; }
                if (proxy.GetLong(RestockMark) < rec.Id) left.Add(t);
            }
            rec.Targets = left;
            if (unknown > 0 || missing > 0)
                BlotPlugin.Log.LogWarning($"Restock rite {rec.Id}: dropped {unknown} target(s) of an unknown location and {missing} no longer in the world.");
        }

        private static ZDO FindProxy(string target, Dictionary<Vector2s, List<ZDO>> index, out int location)
        {
            location = 0;
            var a = (target ?? "").Split(',');
            if (a.Length != 4 || !int.TryParse(a[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out location)
                || !float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                || !float.TryParse(a[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
                || !float.TryParse(a[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var z)) return null;
            var p = new Vector3(x, y, z);
            if (!index.TryGetValue(ZoneSystem.GetZone(p), out var list)) return null;
            int proxyHash = ProxyHash(), want = location;
            return list.FirstOrDefault(o => o.IsValid() && o.GetPrefab() == proxyHash
                                            && o.GetInt(ZDOVars.s_location) == want && Vector3.Distance(o.GetPosition(), p) < 1f);
        }

        private static void ResolveRegrowth(RiteRecord rec, Dictionary<Vector2s, List<ZDO>> index, bool rolledBack)
        {
            var left = new List<string>();
            foreach (var t in rec.Targets)
            {
                if (!TryZone(t, out var zone) || !ZoneSystem.instance.m_generatedZones.Contains(zone)) continue;
                // A world from before the rite has no marks: put them back.
                if (rolledBack ? MarkZone(zone, index, rec.Id)
                               : ZoneControllers(zone, index).Any(z => z.GetLong(RegrowMark) == rec.Id))
                    left.Add(t);
            }
            rec.Targets = left;
        }

        // Nothing left: keep the record until the world has been saved with the result.
        private static void FinishRite(RiteRecord rec)
        {
            if (rec == null) return;
            _finishedAtSave[rec.Id] = _savesStarted;
            SaveRites();
        }

        // ------------------------------------------------------------ world saves

        [HarmonyPatch(typeof(ZoneSystem), "PrepareSave")]
        private static class Patch_ZoneSystem_PrepareSave
        {
            private static void Postfix() => _savesStarted++;
        }

        [HarmonyPatch(typeof(ZNet), "SaveWorldThread")]
        private static class Patch_ZNet_SaveWorldThread
        {
            private static void Prefix() => _inWorldSave = true;
            private static void Postfix() => _inWorldSave = false;
        }

        [HarmonyPatch(typeof(SaveSystem), "EndSave")]
        private static class Patch_SaveSystem_EndSave
        {
            private static void Postfix(bool writeOK)
            {
                if (_inWorldSave && writeOK) _savesDone = _savesStarted;
            }
        }
    }
}
