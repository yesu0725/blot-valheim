# 05 — Restock and Regrowth (Tiers I and II)

Both run live on the server only and need no client support. They are spread over many
frames (`maxZdoOpsPerFrame`, default 500) so the server never hitches.

## Restock — refill looted locations, dungeons and camps

**Verified mechanics**

- Every placed location is a `LocationProxy` whose ZDO stores the location hash and seed
  (`LocationProxy.SetLocation` → `ZDOVars.s_location`, `s_seed`).
- Placement seeds are deterministic: `WorldGenerator seed + zone.x*4271 + zone.y*9187`
  (`ZoneSystem.PlaceLocations`). Re-spawning with the stored seed gives **the same layout**.
- The server spawns content for zones nobody is standing in with `SpawnMode.Ghost`
  (`ZoneSystem.SpawnLocation`, private — called by reflection).

**Steps per location**

1. Skip it if any object with a `creator` value is within its radius, or its prefab is on the
   skip list. If a player is within `occupiedRadius` (300 m) — or standing inside it — it is
   **queued** and refilled once nobody is near, re-checked every 30 s for up to 60 min (built
   2026-10-02; v0.1.0 skipped those places for good). Waiting never blocks the next rite.
2. Read seed + rotation from the old `LocationProxy`.
3. Delete every non-player object within `max(exteriorRadius, interiorRadius)` at **every
   height** — dungeon interiors sit high above the entrance at the same x/z.
   Deletion = `zdo.SetOwner(ZDOMan.GetSessionID())` then `ZDOMan.DestroyZDO` (it only destroys owned ZDOs).
4. `SpawnLocation(location, seed, pos, rot, SpawnMode.Ghost, list)`.

**Duplicates (v0.2.3).** Locations built by a `DungeonGenerator` (goblin camps, dungeons)
place rooms whose pieces are not in the location prefab, so deleting "the location's prefabs"
misses them. After each respawn Restock removes every old object of the same prefab within 1 m
of an object it just created — the layout is deterministic, so old and new coincide — and wild
creatures within the radius + 20 m are removed first.

**Which locations:** every location with `m_placed == true` (a player has been near it).
The game keeps no "looted" flag; an optional depletion score (emptied containers, `picked`
pickables, destroyed deposits) can limit it later.

**Skip list (default):** `StartTemple`, the trader camps (Haldor, Hildir, Bog Witch), and
Hildir's quest dungeons (so her chests cannot be farmed). Configurable.

## Regrowth — regenerate explored zones

**Verified mechanics**

- Zone generation is decided by the **server** alone: `ZoneSystem.m_generatedZones` (saved in
  the world file). Clients spawn zones with `SpawnMode.Client` and never generate content
  (`ZoneSystem.PokeLocalZone`).
- A zone missing from `m_generatedZones` is generated again the next time it loads
  (`ZoneSystem.SpawnZone` → `PlaceLocations` + `PlaceVegetation` + `PlaceZoneCtrl`).

**Steps per zone**

1. Candidates: every zone in `m_generatedZones` ("explored" — the server does not know each
   player's map fog).
2. Skip if the zone or any neighbour (1-zone buffer) holds: an object with a `creator` value,
   a tombstone, a ship, a portal, a tamed creature, or a Dvergr Expanded companion.
3. Skip if loaded by any peer (queued).
4. Delete every object in the zone, including `TerrainComp` (player terrain edits).
5. `m_generatedZones.Remove(zone)`; if the zone holds a location, set its
   `LocationInstance.m_placed = false`.

Mined-out ore deposits come back only if they are vegetation, not location objects —
this is asset data and is on the in-game test list ([15](15-testing.md)).

## Announcements

Start and finish are posted to chat and Discord ([10](10-discord.md)), with counts:
*"Regrowth complete: 1,284 zones renewed, 97 skipped (player builds), 3 queued (occupied)."*
The admin channel gets object counts and timings.
