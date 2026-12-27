using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace Blot
{
    // Restock and Regrowth run live on the server, a few hundred world objects per frame
    // (docs/05-restock-and-regrowth.md). Neither touches anything a player built, and
    // both leave places near players for later.
    internal static partial class BlotServer
    {
        // Jobs doing work right now. A job that only waits for players to leave yields
        // EnterWaiting and stops counting, so it never blocks the next rite.
        private static int _busyJobs;
        public static bool JobRunning => _busyJobs > 0;
        public static string JobStatus { get; private set; } = "";
        private static readonly object EnterWaiting = new object();

        private static void StartJob(IEnumerator job)
        {
            if (BlotPlugin.Instance == null) return;
            BlotPlugin.Instance.StartCoroutine(RunJob(job));
        }

        private static IEnumerator RunJob(IEnumerator job)
        {
            bool busy = true;
            int session = _session;
            _busyJobs++;
            MarkDirty(state: true);
            while (true)
            {
                object current;
                try
                {
                    if (!Active || session != _session || !job.MoveNext()) break;
                    current = job.Current;
                }
                catch (Exception ex)
                {
                    BlotPlugin.Log.LogError($"Rite job failed: {ex}");
                    Discord.Admin($":x: Blot rite job failed: {ex.Message}");
                    break;
                }
                if (current == EnterWaiting)
                {
                    if (busy) { busy = false; _busyJobs--; MarkDirty(state: true); }
                    yield return null;
                    continue;
                }
                yield return current;
            }
            if (busy) _busyJobs--;
            if (!JobRunning) JobStatus = "";
            MarkDirty(state: true);
        }

        // ------------------------------------------------------------ shared helpers

        public static string PrefabName(GameObject go)
        {
            var n = go != null ? go.name : "";
            int i = n.IndexOf('(');
            if (i >= 0) n = n.Substring(0, i);
            return n.Trim();
        }

        // Objects that keep their zone or place as it is (regrowthProtectPrefabs: tombstones).
        private static HashSet<int> ProtectedPrefabs() =>
            new HashSet<int>(BlotConfig.RegrowthProtectPrefabs.Value.Split(',')
                .Select(s => s.Trim()).Where(s => s.Length > 0).Select(s => s.GetStableHashCode()));

        private static bool IsPlayerMade(ZDO zdo) => zdo.GetLong(ZDOVars.s_creator) != 0L;

        private static readonly int PlayerHash = "Player".GetStableHashCode();

        // Deleting a ZDO needs ownership (invariant 11).
        public static void DestroyZdo(ZDO zdo)
        {
            if (zdo == null || !zdo.IsValid()) return;
            zdo.SetOwner(ZDOMan.GetSessionID());
            var view = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(zdo) : null;
            if (view != null) ZNetScene.instance.Destroy(view.gameObject);
            else ZDOMan.instance.DestroyZDO(zdo);
        }

        private static bool NearPlayer(Vector3 p, float radius)
        {
            foreach (var w in Accounts.Online())
            {
                var q = w.Position;
                if (new Vector2(q.x - p.x, q.z - p.z).magnitude < radius) return true;
            }
            return false;
        }

        // One pass over every object: zone -> objects in it (all heights).
        private static Dictionary<Vector2s, List<ZDO>> IndexByZone()
        {
            var index = new Dictionary<Vector2s, List<ZDO>>();
            foreach (var zdo in ZDOMan.instance.m_objectsByID.Values.ToList())
            {
                if (zdo == null || !zdo.IsValid()) continue;
                var z = ZoneSystem.GetZone(zdo.GetPosition());
                if (!index.TryGetValue(z, out var list)) { list = new List<ZDO>(); index[z] = list; }
                list.Add(zdo);
            }
            return index;
        }

        private static IEnumerable<ZDO> ObjectsWithin(Dictionary<Vector2s, List<ZDO>> index, Vector3 center, float radius)
        {
            var c = ZoneSystem.GetZone(center);
            int span = Mathf.CeilToInt(radius / 64f) + 1;
            for (int x = c.x - span; x <= c.x + span; x++)
                for (int y = c.y - span; y <= c.y + span; y++)
                {
                    if (!index.TryGetValue(new Vector2s(x, y), out var list)) continue;
                    foreach (var zdo in list)
                    {
                        var p = zdo.GetPosition();
                        if (new Vector2(p.x - center.x, p.z - center.z).magnitude <= radius) yield return zdo;
                    }
                }
        }

        private static bool InScope(Vector3 p, float radius, Vector3 center) =>
            radius <= 0f || new Vector2(p.x - center.x, p.z - center.z).magnitude <= radius;

        // ------------------------------------------------------------ Restock

        private static readonly Dictionary<int, HashSet<int>> LocationPrefabSets = new Dictionary<int, HashSet<int>>();

        private enum PlaceResult { Refilled, Built, Near, Skipped, Unknown }
        private static int _restockTwins;    // old objects removed because the respawn put a twin on them

        // radius 0 = the whole world. dry = count only. ignoreOccupancy = a test run by an
        // admin standing right there: players nearby do not hold places back.
        // Places near a player are queued and refilled once nobody is near (up to 60 min),
        // so a rite performed while everyone stands at the Obliterator still reaches them.
        // rec = a paid rite: only its targets, and what is left of it is kept in rites.yaml.
        public static IEnumerator RestockJob(float radius, Vector3 center, bool dry, Action<string> report = null, bool ignoreOccupancy = false,
                                             RiteRecord rec = null, bool resumed = false)
        {
            var sw = Stopwatch.StartNew();
            _restockTwins = 0;
            var zs = ZoneSystem.instance;
            int proxyHash = zs.m_locationProxyPrefab != null ? PrefabName(zs.m_locationProxyPrefab).GetStableHashCode() : "LocationProxy".GetStableHashCode();
            var skip = new HashSet<string>(BlotConfig.RestockSkipLocations.Value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0), StringComparer.OrdinalIgnoreCase);
            var index = IndexByZone();
            var proxies = index.Values.SelectMany(l => l).Where(z => z.GetPrefab() == proxyHash && InScope(z.GetPosition(), radius, center)).ToList();
            var targets = new Dictionary<ZDOID, string>();
            if (rec != null)
            {
                proxies.Clear();
                foreach (var t in rec.Targets)
                {
                    var p = FindProxy(t, index, out _);
                    if (p != null) { proxies.Add(p); targets[p.m_uid] = t; }
                }
            }
            int done = 0, skippedBuilt = 0, skippedList = 0, unknown = 0, ops = 0;
            int budget = Math.Max(50, BlotConfig.MaxZdoOpsPerFrame.Value);
            var queued = new List<ZDOID>();
            // Places that are skipped for good leave the record; refilled ones stay in it, so a
            // world that rolls back gets them again (the mark on the place decides).
            Action<ZDOID> drop = id => { if (rec != null && targets.TryGetValue(id, out var t)) rec.Targets.Remove(t); };
            JobStatus = $"Restock: {proxies.Count} places";
            yield return null;

            foreach (var proxy in proxies)
            {
                int cost;
                var id = proxy.m_uid;
                switch (RestockPlace(proxy, index, skip, dry, ignoreOccupancy, out cost, rec?.Id ?? 0))
                {
                    case PlaceResult.Refilled: done++; break;
                    case PlaceResult.Built: skippedBuilt++; drop(id); break;
                    case PlaceResult.Near: queued.Add(id); break;
                    case PlaceResult.Skipped: skippedList++; drop(id); break;
                    default: unknown++; drop(id); break;
                }
                ops += cost;
                if (ops >= budget) { ops = 0; JobStatus = $"Restock: {done}/{proxies.Count}"; yield return null; }
            }

            var first = $"Restock {(dry ? "(dry run) would refill" : "refilled")} {done} place(s); {queued.Count} near players{(dry ? "" : " wait for them to leave")}; skipped {skippedBuilt} with player builds, {skippedList} on the skip list, {unknown} unknown; {_restockTwins} leftover duplicate(s) removed. {sw.Elapsed.TotalSeconds:0.0} s.";
            BlotPlugin.Log.LogInfo(first);
            report?.Invoke(first);
            if (rec != null) SaveRites();
            bool world = !dry && radius <= 0f;
            if (world && !resumed)
            {
                Announce(queued.Count > 0
                    ? $"Restock: {done} places refilled. {queued.Count} more refill once nobody is near them."
                    : $"Restock complete: {done} places refilled.");
                Discord.Public(queued.Count > 0
                    ? $":classical_building: Restock: {done} places refilled; {queued.Count} more refill once nobody is near them."
                    : $":classical_building: Restock complete: {done} places refilled.");
            }

            // The places near players, as they leave. Waiting does not block other rites.
            if (!dry && queued.Count > 0) yield return EnterWaiting;
            float waitLeft = rec != null ? (float)rec.SecondsLeft : RestockWaitSeconds;
            int late = 0;
            while (!dry && queued.Count > 0 && waitLeft > 0f)
            {
                JobStatus = $"Restock: {queued.Count} place(s) wait for players to leave";
                yield return new WaitForSeconds(30f);
                waitLeft -= 30f;
                index = IndexByZone();
                foreach (var id in queued.ToList())
                {
                    var proxy = ZDOMan.instance.GetZDO(id);
                    // Gone, or already refilled by a later rite.
                    if (proxy == null || (rec != null && proxy.GetLong(RestockMark) >= rec.Id)) { queued.Remove(id); drop(id); continue; }
                    int cost;
                    var r = RestockPlace(proxy, index, skip, false, ignoreOccupancy, out cost, rec?.Id ?? 0);
                    if (r == PlaceResult.Near) continue;
                    queued.Remove(id);
                    if (r == PlaceResult.Refilled) { late++; continue; }
                    drop(id);
                    if (r == PlaceResult.Built) skippedBuilt++;
                }
                if (rec != null) { rec.SecondsLeft = waitLeft; SaveRites(); }
            }

            if (dry) yield break;
            foreach (var id in queued) drop(id);          // gave up on these
            FinishRite(rec);
            var msg = $"Restock{(resumed ? " (resumed)" : "")} finished: {done + late} place(s) refilled ({late} after players left), {queued.Count} still occupied after 60 min, {skippedBuilt} skipped (player builds), {skippedList} on the skip list, {unknown} unknown, {_restockTwins} leftover duplicate(s) removed. {sw.Elapsed.TotalMinutes:0.0} min.";
            BlotPlugin.Log.LogInfo(msg);
            if (late > 0 || queued.Count > 0) report?.Invoke(msg);
            if (world)
            {
                // A resumed rite was announced before the restart: only say what was added now.
                if (resumed && done + late > 0) Announce($"Restock: {done + late} more places refilled.");
                if (resumed && done + late > 0) Discord.Public($":classical_building: Restock: {done + late} more places refilled.");
                else if (!resumed && late > 0) Discord.Public($":classical_building: Restock complete: {done + late} places refilled.");
                Discord.Admin(":classical_building: " + msg);
                AddLog(msg);
            }
        }

        // Refills one location in place. cost = rough number of objects touched.
        private static PlaceResult RestockPlace(ZDO proxy, Dictionary<Vector2s, List<ZDO>> index, HashSet<string> skip, bool dry, bool ignoreOccupancy, out int cost, int riteId = 0)
        {
            cost = 1;
            var zs = ZoneSystem.instance;
            if (proxy == null || !proxy.IsValid()) return PlaceResult.Unknown;
            var loc = zs.GetLocation(proxy.GetInt(ZDOVars.s_location));
            if (loc == null || !loc.m_prefab.IsValid) return PlaceResult.Unknown;
            // Not loc.m_prefab.Name: the game renamed that property in 1.0.32. It fills m_prefabName from it
            // on every version, so this one build runs on servers from before and after the rename.
            var locName = loc.m_prefabName ?? "";
            if (skip.Contains(locName)) return PlaceResult.Skipped;

            var pos = proxy.GetPosition();
            if (zs.IsZoneLoaded(ZoneSystem.GetZone(pos))) return PlaceResult.Near;
            if (!ignoreOccupancy && NearPlayer(pos, BlotConfig.OccupiedRadius.Value)) return PlaceResult.Near;

            float r = Mathf.Max(10f, Mathf.Max(loc.m_exteriorRadius, loc.m_interiorRadius));
            var near = ObjectsWithin(index, pos, r).ToList();
            if (near.Any(z => z.IsValid() && (IsPlayerMade(z) || z.GetBool(ZDOVars.s_tamed)))) return PlaceResult.Built;
            // A tombstone in there holds a player's gear: wait until it has been collected.
            var keep = ProtectedPrefabs();
            if (near.Any(z => z.IsValid() && keep.Contains(z.GetPrefab()))) return PlaceResult.Near;
            if (!ignoreOccupancy && near.Any(z => z.IsValid() && z.GetPrefab() == PlayerHash)) return PlaceResult.Near;
            near.RemoveAll(z => z.GetPrefab() == PlayerHash);

            var set = PrefabSetOf(loc);
            if (set == null) return PlaceResult.Unknown;
            var toDelete = near.Where(z => z.IsValid() && (z == proxy
                                                             || z.GetPosition().y > 2000f
                                                             || set.Contains(z.GetPrefab())
                                                             || IsWildCreature(z))).ToList();
            // The place's mobs may have wandered out: wild creatures up to 20 m beyond it go
            // too, so the new spawners do not add to old survivors.
            var inside = new HashSet<ZDO>(near);
            toDelete.AddRange(ObjectsWithin(index, pos, r + 20f).Where(z => z.IsValid() && !inside.Contains(z) && z.GetPosition().y < 2000f && IsWildCreature(z)));
            cost = toDelete.Count + 20;
            if (dry) return PlaceResult.Refilled;

            int seed = proxy.GetInt(ZDOVars.s_seed);
            var rot = proxy.GetRotation();
            foreach (var z in toDelete) DestroyZdo(z);

            // Everything the respawn creates gets the next ids of our session.
            uint firstNew = ZDOMan.instance.m_nextUid;
            var spawned = new List<GameObject>();
            zs.SpawnLocation(loc, seed, pos, rot, ZoneSystem.SpawnMode.Ghost, spawned);
            foreach (var go in spawned) UnityEngine.Object.Destroy(go);
            uint endNew = ZDOMan.instance.m_nextUid;

            // v0.2.3: a camp built by a DungeonGenerator (goblin camps, ...) places "rooms"
            // whose pieces are not in the location prefab, so they were not deleted above and
            // the camp doubled. The layout is deterministic (seed from the world seed and the
            // generator's position), so every new object lands exactly where its old twin
            // stands: remove every OLD object of the same prefab within 1 m of a new one.
            // That covers room pieces, spawners, chests and pickables of any location type, and
            // also cleans places that were already doubled.
            long session = ZDOMan.GetSessionID();
            var created = new List<ZDO>();
            for (uint id = firstNew; id < endNew; id++)
            {
                var nz = ZDOMan.instance.GetZDO(new ZDOID(session, id));
                if (nz != null) created.Add(nz);
            }
            if (riteId > 0)
            {
                int proxyPrefab = ProxyHash();
                foreach (var nz in created.Where(z => z.GetPrefab() == proxyPrefab)) nz.Set(RestockMark, (long)riteId);
            }
            int fresh = created.Count;
            if (fresh == 0) return PlaceResult.Refilled;

            // Old candidates: wherever the new objects landed (rooms can reach past the
            // location's radius), from the job's index of objects that existed before.
            var newPrefabs = new HashSet<int>(created.Select(z => z.GetPrefab()));
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var z in created)
            {
                var p = z.GetPosition();
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            var zMin = ZoneSystem.GetZone(new Vector3(minX - 1f, 0f, minZ - 1f));
            var zMax = ZoneSystem.GetZone(new Vector3(maxX + 1f, 0f, maxZ + 1f));
            var deleted = new HashSet<ZDO>(toDelete);
            var oldByPrefab = new Dictionary<int, List<ZDO>>();
            for (int zx = zMin.x; zx <= zMax.x; zx++)
                for (int zy = zMin.y; zy <= zMax.y; zy++)
                {
                    if (!index.TryGetValue(new Vector2s(zx, zy), out var list)) continue;
                    foreach (var z in list)
                    {
                        if (!newPrefabs.Contains(z.GetPrefab()) || deleted.Contains(z) || !z.IsValid() || IsPlayerMade(z)) continue;
                        if (z.m_uid.UserID == session && z.m_uid.ID >= firstNew) continue;
                        if (!oldByPrefab.TryGetValue(z.GetPrefab(), out var l)) { l = new List<ZDO>(); oldByPrefab[z.GetPrefab()] = l; }
                        l.Add(z);
                    }
                }
            foreach (var nz in created)
            {
                if (!oldByPrefab.TryGetValue(nz.GetPrefab(), out var olds)) continue;
                var np = nz.GetPosition();
                for (int i = olds.Count - 1; i >= 0; i--)
                {
                    if (Vector3.Distance(olds[i].GetPosition(), np) > 1f) continue;
                    DestroyZdo(olds[i]);
                    olds.RemoveAt(i);
                    _restockTwins++;
                }
            }
            cost += fresh;
            return PlaceResult.Refilled;
        }

        private static bool IsWildCreature(ZDO z)
        {
            if (z.GetBool(ZDOVars.s_tamed)) return false;
            var go = ZNetScene.instance.GetPrefab(z.GetPrefab());
            return go != null && go.GetComponent<Character>() != null && go.GetComponent<Player>() == null;
        }

        private static HashSet<int> PrefabSetOf(ZoneSystem.ZoneLocation loc)
        {
            int key = loc.Hash;
            if (LocationPrefabSets.TryGetValue(key, out var set)) return set;
            try
            {
                loc.m_prefab.Load();
                var asset = loc.m_prefab.Asset;
                if (asset == null) return null;
                set = new HashSet<int>();
                foreach (var view in asset.GetComponentsInChildren<ZNetView>(true))
                    set.Add(PrefabName(view.gameObject).GetStableHashCode());
                LocationPrefabSets[key] = set;
                return set;
            }
            catch (Exception ex)
            {
                BlotPlugin.Log.LogWarning($"Could not read location {loc.m_prefabName}: {ex.Message}");
                return null;
            }
        }

        // ------------------------------------------------------------ Regrowth

        public static IEnumerator RegrowthJob(float radius, Vector3 center, bool dry, Action<string> report = null, bool ignoreOccupancy = false,
                                              RiteRecord rec = null, bool resumed = false)
        {
            var sw = Stopwatch.StartNew();
            var zs = ZoneSystem.instance;
            var index = IndexByZone();
            JobStatus = "Regrowth: looking for player presence";
            yield return null;

            // Player builds, tombstones and tamed creatures are looked for now, never remembered.
            var protectedZones = ZonesWithPlayerPresence(index);

            List<Vector2s> candidates;
            if (rec != null)
            {
                candidates = new List<Vector2s>();
                foreach (var t in rec.Targets) if (TryZone(t, out var zone)) candidates.Add(zone);
                candidates.AddRange(rec.Unmarked);
            }
            else candidates = zs.m_generatedZones.Where(z => InScope(ZoneSystem.GetZonePos(z), radius, center)).ToList();
            int renewed = 0, skippedBuilt = 0, ops = 0;
            int budget = Math.Max(50, BlotConfig.MaxZdoOpsPerFrame.Value);
            var queued = new List<Vector2s>();
            // Zones with a build leave the record. Renewed ones stay in it: without the mark they
            // count as done, and a world that rolls back gets them again.
            Action<Vector2s> drop = zone => rec?.Targets.Remove(ZoneText(zone));

            foreach (var zone in candidates)
            {
                if (rec != null && Taken(zone, index, rec)) { drop(zone); continue; }
                if (protectedZones.Contains(zone)) { skippedBuilt++; drop(zone); continue; }
                if (ZoneOccupied(zone, ignoreOccupancy)) { queued.Add(zone); continue; }
                ops += RegrowZone(zone, index, dry);
                renewed++;
                if (ops >= budget)
                {
                    ops = 0;
                    JobStatus = $"Regrowth: {renewed}/{candidates.Count}";
                    yield return null;
                }
            }
            if (rec != null) SaveRites();

            // Zones near players wait for them to leave (up to 30 min).
            if (!dry && queued.Count > 0) yield return EnterWaiting;
            float waitLeft = rec != null ? (float)rec.SecondsLeft : RegrowthWaitSeconds;
            int lateDone = 0;
            while (!dry && queued.Count > 0 && waitLeft > 0f)
            {
                JobStatus = $"Regrowth: {queued.Count} zone(s) wait for players to leave";
                yield return new WaitForSeconds(30f);
                waitLeft -= 30f;
                index = IndexByZone();
                // Players were near these zones: they may have built, tamed or died there since.
                protectedZones = ZonesWithPlayerPresence(index);
                foreach (var zone in queued.ToList())
                {
                    if (protectedZones.Contains(zone)) { queued.Remove(zone); drop(zone); skippedBuilt++; continue; }
                    // A client that owned the zone controller can overwrite our mark: set it again,
                    // unless a later rite has taken the zone over or it is already gone.
                    if (rec != null)
                    {
                        if (Taken(zone, index, rec)) { queued.Remove(zone); drop(zone); continue; }
                        MarkZone(zone, index, rec.Id);
                    }
                    if (ZoneOccupied(zone, ignoreOccupancy)) continue;
                    RegrowZone(zone, index, false);
                    queued.Remove(zone);
                    lateDone++;
                }
                if (rec != null) { rec.SecondsLeft = waitLeft; SaveRites(); }
            }
            if (!dry)
            {
                foreach (var zone in queued) drop(zone);          // gave up on these
                FinishRite(rec);
            }

            var msg = $"Regrowth {(dry ? "(dry run) would renew" : resumed ? "(resumed) complete:" : "complete:")} {renewed + lateDone} zone(s) renewed, {skippedBuilt} skipped (player presence), {queued.Count} still occupied. {sw.Elapsed.TotalSeconds:0.0} s.";
            BlotPlugin.Log.LogInfo(msg);
            report?.Invoke(msg);
            if (!dry && radius <= 0f && (!resumed || renewed + lateDone > 0))
            {
                var what = resumed ? $"Regrowth complete: {renewed + lateDone} more zones renewed." : $"Regrowth complete: {renewed + lateDone} zones renewed.";
                Announce(what);
                Discord.Public($":herb: {what.TrimEnd('.')}, {skippedBuilt} skipped (player builds).");
                Discord.Admin(":herb: " + msg);
                AddLog(msg);
            }
        }

        // Already gone, or a later rite has taken it over. (What is left to do after a restart is
        // decided by the marks, in ResolveRegrowth.)
        private static bool Taken(Vector2s zone, Dictionary<Vector2s, List<ZDO>> index, RiteRecord rec) =>
            !ZoneSystem.instance.m_generatedZones.Contains(zone)
            || ZoneControllers(zone, index).Any(z => z.GetLong(RegrowMark) > rec.Id);

        // Every zone holding a player build, a tamed creature or a tombstone, and its 8 neighbours.
        private static HashSet<Vector2s> ZonesWithPlayerPresence(Dictionary<Vector2s, List<ZDO>> index)
        {
            var keep = ProtectedPrefabs();
            var zones = new HashSet<Vector2s>();
            foreach (var kv in index)
            {
                foreach (var z in kv.Value)
                {
                    if (!(IsPlayerMade(z) || z.GetBool(ZDOVars.s_tamed) || keep.Contains(z.GetPrefab()))) continue;
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            zones.Add(new Vector2s(kv.Key.x + dx, kv.Key.y + dy));
                    break;
                }
            }
            return zones;
        }

        private static bool ZoneOccupied(Vector2s zone, bool ignoreOccupancy) =>
            ZoneSystem.instance.IsZoneLoaded(zone)
            || (!ignoreOccupancy && NearPlayer(ZoneSystem.GetZonePos(zone), BlotConfig.OccupiedRadius.Value));

        // Deletes everything in the zone (terrain edits included) and lets the game
        // generate it again the next time someone comes near.
        private static int RegrowZone(Vector2s zone, Dictionary<Vector2s, List<ZDO>> index, bool dry)
        {
            int n = 0;
            if (index.TryGetValue(zone, out var list))
            {
                foreach (var z in list)
                {
                    if (!z.IsValid() || z.GetPrefab() == PlayerHash) continue;
                    if (!dry) DestroyZdo(z);
                    n++;
                }
            }
            if (dry) return n;
            var zs = ZoneSystem.instance;
            zs.m_generatedZones.Remove(zone);
            if (zs.m_locationInstances.TryGetValue(zone, out var li))
            {
                li.m_placed = false;
                zs.m_locationInstances[zone] = li;
            }
            return n + 1;
        }
    }
}
