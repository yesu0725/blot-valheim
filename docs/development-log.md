# Development log

Newest first. **v0.1.0 code written 2026-10-01**; first in-game test round 2026-10-02;
**Ragnarök removed 2026-11-13 (v0.3.0)** — entries before that describe features that no longer
exist.

## 2026-12-27 — v0.4.0: rites survive a restart

Owner approved. Waiting targets of Restock and Regrowth were only in memory. They are now in
`rites.yaml`, with "done" read from marks inside the world save
([05](05-restock-and-regrowth.md#restarts-and-crashes-040)). Decisions: on a rolled-back world
the paid rite is applied again; where there is no evidence, nothing is deleted; votes are not
stored (nothing spent). Also: a job of a previous world on a local host now stops when another
world loads. Checked with a harness on dedicated servers (players simulated). **In-game test
pending.**

## 2026-12-27 — v0.3.2: Valheim 1.0.32, and protecting what players leave behind

- 1.0.32 renamed `SoftReference<T>.Name` to `name` and changed its `==` operator, so
  `RestockPlace` threw `MissingMethodException` before touching anything. It now uses
  `ZoneLocation.m_prefabName` and `SoftReference.IsValid`, which exist on 1.0.16 and 1.0.32.
- Regrowth computed the protected zones once, then waited up to 30 minutes for players to leave
  the queued zones, and deleted what they had built meanwhile. Protection is now recomputed with
  every new index.
- Restock deleted every object in a dungeon interior, tombstones included. `regrowthProtectPrefabs`
  now holds a place back (it waits), and tamed creatures count like a build (skipped).
- Client-reported stacks are clamped and scored without overflow; server-to-client messages count
  only from the server; the server drops routed RPCs whose claimed sender is not the peer.
- Checked: compiles, all references and patches resolve on client and server 1.0.32 and server
  1.0.16, loads on a 1.0.32 dedicated server. Not yet tested in game.

## 2026-11-15 — v0.3.1: live, server-authoritative offering list

Owner: the mod should write a YAML with every item that can be sacrificed and its points,
editable live; on a dedicated server the server's list is authoritative, and a player's local
record must never be used on a server.

- `offerings.yaml` now lists all 82 default offerings (the 59 one-point creature trophies were
  previously covered by the `Trophy*` rule). `defaultTrophyPoints` defaults to 0 so removing a
  line really stops it scoring; other mods' trophies must be listed (or the setting raised).
- The server checks both table files every second and reloads one once its write time is
  stable; a file with a mistake keeps the last good table and is reported (log, Blot log,
  admin Discord). A deleted file is rewritten with the defaults. `blot reload` still exists.
- The tables are loaded only when this machine runs a world (`OnWorldLoaded`), not at plugin
  load: a client joining a server never writes or reads them. Scoring was already server-side
  (the client only reports what burned).
- Records were already per world (`config/Blot/<worldUid>/`, server-side only); the server now
  also clears the world's state and contributions from memory at `ZNet.Shutdown`.
- A 0.3.0 `offerings.yaml` is upgraded on first load (missing defaults added, 1 → 0 for
  `defaultTrophyPoints`, file rewritten in the new commented format).
- Verified outside the game with a harness calling `Tables` (first start, edit, broken file,
  bad values, deleted file, 0.3.0 upgrade). Not yet tested in game.

## 2026-11-14 — GitHub wiki

`wiki/` holds a player and admin wiki in GitHub-wiki form (15 pages + `_Sidebar.md`): offerings,
every scoring item, checking points, blessings, rites and the vote, Restock, Regrowth,
commands, installation, configuration, admin/test commands, Discord + ServerGuard,
compatibility, FAQ. Trophy names and the full list of the game's 72 `Trophy*` prefabs were read
from the game files (localization TextAsset in `resources.assets`, prefabs in bundle
`c4210710`); `TrophyDeerWhite` has no English name there yet.

## 2026-11-13 — v0.3.0: Ragnarök removed; the mod is now "Blót"

Owner: *"get rid of the Ragnarok idea and everything associated with it."* Asked and answered
the same day:

| Question | Answer |
|---|---|
| The Heritage Stone only kept bases through Ragnarök | **Removed** |
| The finishers' permanent blessing and combat-difficulty vote | **Removed** |
| Per-account totals and blessing milestones with no cycle to reset them | **Lifetime totals** — they only grow |
| The name "Blót — Cycle of Ragnarök" | **"Blót"** (GUID, DLL and install folder unchanged) |

**Removed:** the Ragnarök rite (countdown, world end, backups, new seed, boot purge, key reset),
terrain stamps, the Day-1 offset, first-join handling (spawn point / map reset, boss-key strip),
the finisher system (boss-kill credit, required finishers, skill penalty, item wipe, Heirloom
Kits, ServerGuard seal + ledger reset), Lifthrasir titles, the finishers' choice, the Heritage
Stone. Commands `blot rite/perform ragnarok`, `blot ragnarok`, `title`, `kit`, `choose`,
`permanent`, `difficulty`, `choices` and the tests `finisher`, `credit`, `ragnarok dry`,
`penalty`, `kit`, `title`, `day`. RPCs `Blot_Hello`, `PenaltyApplied`, `StoneToggle`, `Penalty`,
`Titles`, `Stamp`. Config sections `[Finishers]`, `[Ragnarok]`, `[Heritage]`, `ragnarokCost`,
`finalBossKey`. Files `ServerRagnarok`, `ServerChoices`, `ServerCredit`, `ServerPlayers`,
`NewCycle`, `Stamps`, `DayOffset`, `HeritageStone`; docs 06, 07, 08, 09, 16, the item-set and
world-modifier research and their scripts.

**Kept:** offerings and the pool, the daily cap, timed blessings, Restock and Regrowth with the
vote, the Rite panel, Discord, the ServerGuard bridge (now only `PostDiscord` and `IsStaff`).

**Changed:**

- No cycle: `state.yaml` drops `cycle`, the day offset and the countdown; an account's number
  is its lifetime total (`contributions.yaml` keeps the `allTime` key); boss/Lord items score
  full value once per account, ever.
- `Blot_State` is version 4 (rites sent as a list). Jotunn's Minor check already keeps 0.2.x
  clients out.
- Upgrading a 0.2.x world: a permanent blessing or difficulty set by `blot permanent` /
  `blot difficulty` is rolled back once at boot; placed Heritage Stones are destroyed by the game
  itself when their zone loads (unknown prefab, `ZNetScene.CreateObject`). Their materials are
  not refunded. Files only Ragnarök used are left on disk, unread.
- The Gale profile *HB Test* no longer exists on this machine: `Blot.csproj` now takes BepInEx,
  Jotunn and YamlDotNet from the test server when the profile is missing, and skips the client
  copy.
- 2026-11-14: owner chose the Gale profile **TG Mods Only** as the test client; `TEST_PROFILE_DIR`
  points there (the server fallback stays for machines without it).

## 2026-10-02 — v0.2.3: Restock doubled a goblin camp; yellow panel; stone wake effect

| Report | Cause | Fix |
|---|---|---|
| Restock reset a goblin camp but **everything in it doubled**, structures especially | Camps are built by a `DungeonGenerator` that places **rooms**; room pieces (walls, tents, spawners, chests) are not in the location prefab's own ZNetView list, which was all Restock deleted. The respawn then built a second camp on top | After each respawn, Restock collects every object it just created (the session's new ZDO ids) and removes **every old object of the same prefab within 1 m** of one — the layout is deterministic (`DungeonGenerator.GetSeed`: world seed + zone + generator position; locations use the stored seed), so twins coincide. Search area = where the new objects landed (rooms reach past the location radius). This also cleans places already doubled. The report counts "leftover duplicates removed" |
| Would creatures double too? | Camp mobs come from `CreatureSpawner`s in the rooms (now removed with their twins) and from creatures standing in the camp | Wild (untamed) creatures within the location radius **+ 20 m** are removed before the respawn, so the new spawners do not add to survivors. Verified by reading the code, not yet in game |
| Rite panel came out **yellow** | 0.2.2 copied `woodpanel_container_mask` — a flat mask shape the game tints | Mask sprites skipped; the chest's own `woodpanel_container` preferred |
| Add an effect when waking the Heritage Stone (not the ward's) | — | Every client watches the stone's "awake" flag and plays `wakeEffects` (default the Start Temple guardian-stone glow `fx_GP_Stone` + the Waystone rune sound `sfx_runestone_activate`) or `sleepEffects` (`vfx_odin_despawn`); fallbacks if not loaded (`vfx_offering`, `sfx_offering`, `fx_GP_Activation`). Networked effects are spawned once by the stone's owner. The Dvergr model's lights are on only while awake |

## 2026-10-02 — v0.2.2: stone wake refused, transparent panel

| Report | Cause | Fix |
|---|---|---|
| The builder cannot wake the Heritage Stone ("Only the one who raised this Heritage Stone can wake it" — the server's message) | The server compared the stone's creator with `ZNetPeer.m_playerID`, which is **always 0** in this build: the server registers the `PlayerID` RPC but no client ever sends it | The player id is read from the player's character ZDO (`playerID`, what `Player.GetPlayerID()` returns): `Who.PlayerId`. A refusal now logs both ids. The Ragnarök "your stone is asleep" reminder had the same bug |
| Rite panel background fully transparent (fonts and buttons fine) | The "largest image in the container panel" was `darken_blob`, a nearly transparent shadow | Only opaque `woodpanel` sprites from the inventory are copied (container panel first), else Jotunn's copy of the game's wood panel. The log lists the inventory sprites it saw |

## 2026-10-02 — v0.2.1: Heritage Stone fixes + inventory-style windows

Owner feedback after placing a Heritage Stone and opening the Rite panel:

| Report | Cause | Fix |
|---|---|---|
| Players pass through it; cannot interact; cannot remove it with the hammer | The Dvergr model copy had its colliders destroyed, and the ward's own model (with its colliders) was hidden — no collider at all. Hover/use, removal and placement all raycast for colliders | Keep the Dvergr colliders, enable them, move them to the `piece` layer; fit a box to the mesh if the prop has none. Removal then works like any piece (workbench in range) |
| Recipe: Deep North boss trophy, else Ashlands boss trophy; a rare stone | The game has no Deep North trophy (asset research: FrozenKing drops FrozenKingDrop + CrownJewel) | `@bosstrophy` → first existing of `TrophyFrozenKing,TrophyFader` (Fader today); **BlackMarble** ×20 + Thunderstone ×5. The 0.1 default in an existing cfg is migrated |
| Building should need every vanilla boss, by ServerGuard personal keys | — | Client: `HaveRequirements` postfix (the player's own keys with ServerGuard progression, else world keys) + a message naming the missing bosses. Server: checked again when waking (ServerGuard `GetAccountKeys`). Deep North boss included as a vanilla boss *(design reading — `requiredKeys` can drop it)* |
| Rite panel should look like the inventory, same fonts and sizes | IMGUI default skin | uGUI panels copying `InventoryGui`'s background, TMP text styles and Take-all button at runtime |

Also found while doing this: the game reads keys only through `ZInput`; the 0.2.0 Left-Alt
check used `UnityEngine.Input`, which can throw under the game's input system (and the
fallback then did nothing). Now `ZInput.GetKey`.

Version 0.2.1 (compatible with 0.2.0 clients' network data). Built, copied to both test
installs, not tested in game.

## 2026-10-02 — v0.2.0: the finishers' choice (permanent blessing + difficulty)

Owner request: at Ragnarök, finishers set a **permanent blessing** as their reward — only one
active per cycle; next Ragnarök they choose another or keep it — and the **global difficulty**,
using the world-modifier settings. Built as doc 16 (removed in 0.3.0):

- **Who decides:** the cycle's finishers, by vote during the countdown (one vote per account,
  changeable). Most votes wins; a tie or no votes keeps the current one. *(Design choice — the
  request said "players"; finishers are the ones being rewarded, and several of them need a rule
  to agree on one blessing.)*
- **Difficulty = the game's Combat world modifier** (Very Easy … Very Hard), values read from
  the asset data with the new `tools/asset-research/find_world_modifiers.py`
  (research doc removed in 0.3.0). Not the overall difficulty slider: its
  Casual/Hardcore levels add passive mobs, no map, no portals and item loss. *(Design choice.)*
- **Truce of the Gods is not offered** as a permanent blessing by default (permanent passive
  monsters); `permanentBlessingChoices` can add it. *(Design choice.)*
- State payload extended → version bumped to **0.2.0** so a 0.1.0 client is refused.
- Built clean, copied to both test installs. Not tested in game.

## 2026-10-02 — first test round: fixes, and rites spend only their cost

Owner's test results: offerings 3–6, 9 passed; blessings 1, 3, 7 passed, 4 failed; rites 1, 2,
5–7 passed, 3 failed; Restock 1 passed, 2 failed. Server/client logs read for each failure.

| Failure | Cause (from the logs / code) | Fix |
|---|---|---|
| Blessing 4: no notice, monsters aggressive | The command was `blot test bless truce_of_gods 5`; the id is `truce_of_the_gods`, so the reply was "no blessing" and nothing started | Blessing names are forgiving: case, spaces, `_`, apostrophes, "the"/"of" ignored; a unique prefix (`truce`) works |
| Rites 3: no Rite panel | The game's alt-interact is the **AltPlace** key (Left Shift), not Alt (`Player.cs:900`); the hover text wrongly said "Alt" | Hover shows `$KEY_AltPlace + $KEY_Use` like vanilla; Left/Right Alt + Use also opens it |
| Restock 2 | The non-dry test never reached the server (only dry runs logged). The full rite at 23:30 refilled 44 places and **skipped 39 near players for good** — the "queued until empty" part of the design was only built for Regrowth. Also the admin's own character inside a camp counted as "player builds" | Restock queues places near players and refills them as players leave (30 s checks, 60 min); a player character counts as "near", not "built"; the waiting phase does not block other rites; test runs ignore nearby players through a parameter instead of changing the config |

Also seen: the first trophies burned scored 0 as **cheated** — console-spawned items are
flagged by the game, so that was correct; real kills score.

**Decision (owner):** a rite spends **only its cost** from the pool, not the whole pool. Admin
`blot perform` takes nothing. After a rite, rites the pool can no longer pay for are announced
again when it can. Ragnarök still empties the pool at the start of the next cycle.


## 2026-10-01 — v0.1.0: first build of the whole mod

- Code under `src/` (layout in [CLAUDE.md](../CLAUDE.md#code-layout-src)): offerings capture +
  scoring + daily cap, blessings, boss credit (ServerGuard event or Blót's own), rites + vote,
  Restock and Regrowth jobs, Ragnarök (countdown, live end, seed swap, boot purge, stamps,
  backups), finisher penalty + Heirloom Kits, titles on nameplates, Day 1 offset, Heritage
  Stone, Discord, `blot` commands and the `blot test` helpers ([13](13-architecture.md)).
- `dotnet build -c Release` in `src/`: 0 errors, 0 warnings, no `ValueTuple` in the DLL. Every
  build copies `Blot.dll` to the Gale *HB Test* profile and the dedicated modded test server
  (`plugins/TaegukGaming-Blot/`, delete-before-copy so Gale's hard links are never written through).
- ServerGuard 2.2.0 gained `ServerGuardApi.IsStaff(steamId)` so its staff can run Blót's admin
  commands (rebuilt + copied to both test installs).
- In-game checklist rewritten for the build: [15-testing.md](15-testing.md).

**Changed from the design while building (verified in the decompiled game)**

| Design said | Built | Why |
|---|---|---|
| Day offset on `EnvMan.GetDay(double)` | `GetDay()` + `GetCurrentDay()` | `SkipToMorning` uses `GetDay(double)`; an offset there rewinds time on sleep |
| Data files `*.json` | `*.yaml` (YamlDotNet, atomic) | Same as ServerGuard/ServerGuide; no JSON library needed |
| Standalone credit via client `Character.OnDeath` → `Blot_BossDown` | Server prefix on `ZoneSystem.RPC_SetGlobalKey` | Server-only, same method as ServerGuard, one less RPC |
| Keys set through `ZoneSystem.SetGlobalKey` | `GlobalKeyAdd`/`GlobalKeyRemove` + `SendGlobalKeys` directly | The routed RPC may not be registered when the world loads |
| Feast of Valhalla `FoodRate` x1.5 | x0.67 | The modifier speeds up food drain |
| Heritage Stone = clone of `dverger_guardstone` | Clone of `guard_stone` (ward) wearing the Dvergr model | Gets the game's own Piece/WearNTear/ring; PrivateArea removed |
| Heritage limit 2 per account at placement | Enforced when a stone is **woken** (server-side) | Only awake stones matter at Ragnarök |
| Recipe "1 boss trophy (any)" | `TrophyEikthyr` (config `recipe`) | Jotunn requirements cannot express "any of" |
| Kit overflow → Heirloom chest | Dropped at the player's feet | Inventory was just wiped; chest not built |
| Titles in chat | Nameplates only | Chat prints names from the user id after an async check |
| Terrain edits cut to the footprint | A zone's whole `TerrainComp` is kept when the zone touches a footprint | Cutting the compiled terrain data is not built yet |
| Pending reset file deleted at boot | Deleted after the first world save of the new cycle | A crash before that save re-applies the reset instead of reverting silently |

**Known gaps in v0.1.0**: chat titles, Heirloom chest, the per-footprint terrain cut, the
optional Restock "depletion score", the Start Temple class-choice panel is a plain IMGUI window,
`blessing vote` (players picking the 3rd-milestone blessing) not built — the random pick is.


## 2026-10-01 — ServerGuard `sg test` commands, test build installed

- ServerGuard 2.2.0 gained `sg test` (`ServerTest.cs`) so the parts Blót depends on can be tested
  before Blót exists: `kill [player] <boss>` (credit through the real path, via the new
  `ApplyProgressCredit` split out of `OnProgressKeySet`, then the world key), `reset <patterns>
  [altars] [confirm]` (`ServerGuardApi.ResetProgress`; dry run without `confirm`), `listen`
  (`ProgressCredited` → admin channel), `discord`, `raid <event>|stop`, `api`.
- Checklist: `Valheim-ServerGuard/claude/testing-2.2.0.md` (boot, `sg test`, progression + boss
  fix, API, seal, regression).
- Built and copied by the csproj targets to the dedicated test server and the Gale *HB Test*
  profile (`plugins/TaegukGaming-Valheim_ServerGuard/`, same MD5 as the build). Not tested in
  game, not committed.

## 2026-09-27 — ServerGuard inventory seal built

- New in ServerGuard 2.2.0: `ServerSeal.cs` (server) + `ClientSeal.cs` (client), API
  `SealInventories` / `UnsealAll` / `IsSealed`, `sg seal list|show|add|remove|clear`, setting
  `enableInventorySeal` (on), ledger `conf/seals.yaml`, RPCs `ServerGuard_SealHello` / `_SealState` /
  `_SealManifest` / `_SealRemoved`. Wired into `ServerPlugin.cs` (boot load, loop, watcher, RPC
  registration, `sg` dispatch/help/audit, reload, shutdown flush, disconnect cleanup) and
  `ClientPlugin.cs` (loop start, RPC registration).
- Design changes vs the sketch: hello during the loading screen + check in the spawn frame (no
  drop-and-pick-up window); manifests on change instead of every 15 s; hello re-sent after 10 s
  (max 3) in case it raced the server's handler registration.
- Compiled clean to scratch (0 errors; only the pre-existing CS0618); no `ValueTuple` in the IL.
  **Not tested in game, not committed.** Docs: ServerGuard `claude/features-and-rules.md`
  (*Inventory seal*), `rpc-protocol.md`, `settings-reference.md`, `public-api.md`, CHANGELOG,
  README, wiki `Admin-Commands` + `Configuration`.

## 2026-09-27 — Decisions round 4

- **ServerGuard API ships as 2.2.0** (not folded into 2.1.0). 2.1.0 was never released on its
  own, so every version site was bumped to 2.2.0 (plugin constant, csproj, Thunderstore manifest
  + README, CHANGELOG heading, README "New in 2.2.0", CLAUDE.md, IMPLEMENTATION_SUMMARY, wiki).
  Rebuilt clean to scratch; DLL FileVersion 2.2.0.0. Not committed, not released.
- **Rite vote on by default:** a rite proposal needs yes from more than half of the online
  contributors within 120 s; the pool is spent only when it passes ([01](01-pool-and-rites.md#the-rite-vote-on-by-default)).
- **ServerGuard blocks the item-parking loophole**, not InterServerPortal: a planned 2.2.0
  "inventory seal" (`SealInventories` / `UnsealAll`) removes items a sealed finisher brings from
  another world (doc 07, removed in 0.3.0).
  Seal lasts the whole cycle by default. Not built yet.
- **Tamed animals and Dvergr companions are lost at Ragnarök** (pieces-only rule confirmed).
- The ServerGuard boss-key detection and naming fixes were split into a separate task
  (running in its own session).

## 2026-09-27 — Requirements round 3, ServerGuard API, asset research

**Requirements from the owner**

- Performing any rite resets the counter (pool) to 0; a player chooses when.
- Boss offerings score by biome: Eikthyr least, Deep North boss most.
- Anti-farm daily cap, on by default.
- Required finishers: 1 on a local world, 10 on a dedicated server.
- At Ragnarök, finishers: skills to 50 %, all items deleted incl. what they crafted in their
  bases; Heritage Stone keeps build pieces only; finishers get a game item set ranked by times
  finished; everyone restarts at the Start Temple.
- Heritage Stone uses the Dvergr ward skin.
- Biome Lords keys are reset at Ragnarök.
- Every rite and blessing is announced on Discord.
- Add the ServerGuard 2.2 API; keep project records in this folder.

**Done**

- ServerGuard: added `ServerGuardApi` (`ServerGuardApi.cs`) + one hook in
  `ServerProgression.OnProgressKeySet`; documented in `claude/public-api.md`, CLAUDE.md index,
  CHANGELOG "2.2.0 (unreleased)". Compiled clean (0 errors; one pre-existing CS0618 warning)
  to a scratch folder with the test-install copy targets disabled. Version constants left at
  2.1.0. **Not committed.**
- Asset research with UnityPy (scripts in `tools/asset-research/`):
  - **Deep North boss = FrozenKing**, three phases; final key `defeated_frozenking_p3`;
    drops `FrozenKingDrop` + `CrownJewel`, **no trophy**. Elaking is not a boss.
  - Unknown-boss auto-detection would be ambiguous (`defeated_frozenking`,
    `defeated_frozenking_p3`, `defeated_hive`) → final key is named in config.
  - 24 item sets; ranked ladder for Heirloom Kits; 9 sets excluded.
  - Dvergr ward = `dverger_guardstone` world prop.
- Code findings: `ItemSets.TryGetSet` taints items + wipes known recipes (don't use);
  `ZNet.IsDedicated()` is always true in the server build (use the headless test);
  `Game.FindSpawnPoint` falls back to the Start Temple; `Skills.LowerAllSkills` is patched by
  valheim-donations' Soulkeeper (halve skills directly).
- Project docs written (this folder); design doc updated.

## 2026-09-27 — Design doc and compatibility review

- Published the design doc (Claude Docs):
  <https://claude.ai/code/artifact/6958be5d-1beb-4d52-82b1-9e6103431759>
- Owner decisions: final boss = Deep North boss; credit per account; Ragnarök resets vanilla
  boss keys; boost timers count only while players are online; work standalone and with
  ServerGuard's personal keys; stay compatible with the sibling mods.
- Read every Harmony patch target in Dvergr Expanded, InterServerPortal, ServerGuide,
  Biome Lords, valheim-donations, ServerGuard → [12-compatibility.md](12-compatibility.md).

## 2026-09-27 — Name

- Chosen: **Blót** (a Norse sacrificial feast) — "Blót — Cycle of Ragnarök" (shortened to
  "Blót" on 2026-11-13 when Ragnarök was removed).
- Finisher title from the Völuspá: **Lífþrasir** (ASCII in game: `Lifthrasir`).

## 2026-09-27 — Rewards and gates

- Added timed XP (`SkillGainRate`) and drop (`ResourceRate`) boosts; boss gates per tier;
  10 finishers for Ragnarök; titles.
- Findings: world-modifier changes are written into `World.m_startingGlobalKeys` (must be
  rolled back); achievement difficulty is unaffected; vanilla per-player boss keys are not a
  reliable "who took part" record → track participation with attacker flags.
- Proposed further world-modifier blessings (Bifrost Hour, Valkyrie's Grace, …).

## 2026-09-27 — Feasibility

- Decompiled the dedicated server's `assembly_valheim.dll` (2026-09-26) and checked each idea.
- Restock and Regrowth: feasible, server-only.
- New seed with kept bases: feasible with a restart + client mod; ±8 m terrain clamp →
  world-generator stamps; day reset must be a display offset (absolute timestamps).

## Decisions

| Date | Decision | By |
|---|---|---|
| 2026-11-13 | **Remove Ragnarök and everything tied to it** (Heritage Stone, finishers, kits, titles, finishers' choice); rows below about those are **superseded** | Owner |
| 2026-11-13 | Contributions and milestones are lifetime totals | Owner |
| 2026-11-13 | The mod is named "Blót" | Owner |
| 2026-09-27 | Three rites on one pool; performing any rite spends the whole pool (**superseded 2026-10-02**) | Owner |
| 2026-10-02 | A rite spends only its cost from the pool | Owner |
| 2026-11-15 | `offerings.yaml` lists every offering, reloads live, and is server-authoritative; unlisted trophies score 0 by default | Owner (default 0: design) |
| 2026-11-14 | In-game blessing name stays "Blot Blessing" (not "Boon") | Owner |
| 2026-10-02 | Finishers choose the next world's permanent blessing (one at a time, keep allowed) and difficulty at each Ragnarök | Owner |
| 2026-10-02 | Choice by finisher vote, most votes wins, tie/no votes keeps; difficulty = Combat world modifier; Truce excluded by default | Design |
| 2026-10-02 | Heritage Stone: BlackMarble ×20, Thunderstone ×5, Deep North trophy else Fader's; needs every vanilla boss (personal keys with ServerGuard); removable with the hammer | Owner (+ Deep North boss counted as vanilla: design) |
| 2026-10-02 | Blót windows copy the inventory UI (panel, fonts, buttons) | Owner |
| 2026-09-27 | Separate "offered this cycle" number for blessings and finisher contribution | Design |
| 2026-09-27 | Boss offerings 10 / 20 / 35 / 50 / 70 / 95 / 125 / 160 by biome; Lords half | Design (owner: by biome) |
| 2026-09-27 | Daily cap 200 points per account, on; boss/Lord full-value offerings exempt | Design (owner: cap on) |
| 2026-09-27 | Final boss key `defeated_frozenking_p3`, named not detected | Asset research |
| 2026-09-27 | Required finishers: auto 10 (headless) / 1 (local) | Owner |
| 2026-09-27 | Finisher penalty per account (every character), applied on first join | Design (follows per-account credit) |
| 2026-09-27 | Heritage keeps build pieces only, for every base | Owner |
| 2026-09-27 | Heirloom Kits from the game's item sets, ranked Meadows → Deep North; class choice from rank 7 | Owner + design |
| 2026-09-27 | ServerGuard API ships as 2.2.0 | Owner |
| 2026-09-27 | Rite vote on: yes from more than half of online contributors within 120 s | Owner (rule details: design) |
| 2026-09-27 | Item-parking loophole blocked by a ServerGuard inventory seal on finisher accounts for the whole cycle | Owner (mechanism + duration: design) |
| 2026-09-27 | Tamed animals and Dvergr companions are lost at Ragnarök | Owner |
| 2026-09-27 | Everyone respawns at the Start Temple after Ragnarök | Owner |
| 2026-09-27 | World id kept across Ragnarök | Design (ServerGuard ledger binding) |
| 2026-09-27 | Reset `defeated_*` + `biomelords_defeated_*` | Owner |
| 2026-09-27 | Discord for every rite and blessing, via ServerGuard API or own webhooks | Owner |
| 2026-09-27 | Heritage Stone = clone of `dverger_guardstone` | Owner |

## Open decisions

1. **valheim-donations**: add the `valcoin` tag on shop-granted items?

(Dropped with Ragnarök on 2026-11-13: finisher-crafted items, raid-key reset, kit balance,
seal duration.)

### Resolved

| Question | Answer (2026-09-27) |
|---|---|
| Rite griefing | Vote on by default |
| InterServerPortal loophole | ServerGuard inventory seal |
| Tames and Dvergr companions | Lost at Ragnarök |
| ServerGuard API version | 2.2.0 |
| ServerGuard `IsBossKey` / key names | Being fixed in a separate session |
