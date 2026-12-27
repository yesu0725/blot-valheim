# Blót — AI Context File

Entry point for Claude Code sessions on this project. Read this first, then the doc for the
part you are working on.

## Project identity

| Item | Value |
|---|---|
| **Status** | **v0.3.2** (2026-12-27): Restock works on Valheim 1.0.32, Regrowth and Restock protect what players left behind. v0.3.1 (2026-11-15): live, server-authoritative `offerings.yaml` with the full list. v0.3.0 (2026-11-13) removed Ragnarök and everything tied to it. None tested in game yet (0.3.2 boots on a 1.0.32 dedicated server) |
| **Name** | Blót (Norse sacrificial feast). Was "Blót — Cycle of Ragnarök" until 0.3.0; the folder keeps the old name |
| **GUID** | `com.taeguk.valheim.blot` (assembly `Blot.dll`, plugin class `Blot.BlotPlugin`) |
| **Stack** | BepInEx 5, HarmonyX, Jotunn, BepInEx.AssemblyPublicizer, net48 — same as the sibling mods |
| **Sides** | One DLL on the dedicated server **and every client** (required: Jotunn `EveryoneMustHaveMod`) |
| **Game verified against** | Valheim 1.0.32 (network 42) `assembly_valheim.dll`, client and dedicated server, 2026-12-27; same build still runs on 1.0.16 + client asset bundles read 2026-09-27 |
| **Design doc** | <https://claude.ai/code/artifact/6958be5d-1beb-4d52-82b1-9e6103431759> (Claude Docs) |

## What the mod does

The Obliterator becomes a server-wide altar. Burned trophies and items become points:

1. **Offerings** fill a shared **pool** and each account's lifetime total (daily cap on).
2. **Blessings** — timed XP, drops and other world-modifier boosts each time the realm's total
   crosses a milestone; timers run only while someone is online.
3. **Rites** — after a vote, a player spends a rite's **cost** from the pool (the rest stays):
   - **Restock** (The Elder): refill looted locations, dungeons, camps.
   - **Regrowth** (Yagluth): regenerate explored zones without player builds.

There is no cycle, world reset or Ragnarök (removed 2026-11-13, see the development log).

## Critical invariants — read before writing code

1. **Never roll back `ZNet.m_netTime`.** Crops, fermenters, beehives, smelters, taming and more
   store absolute timestamps.
2. **Hook `Incinerator.Incinerate` (the coroutine), not `OnIncinerate`** — Dvergr Expanded's
   seal ritual replaces `OnIncinerate`; conversions run before `RemoveAll()`.
3. **`ZNet.IsDedicated()` is always true in the server build.** Detect dedicated vs local with
   the headless test (`SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null`).
4. **Roll back blessing modifiers on every boot** — `GlobalKeyAdd` writes server options into
   `World.m_startingGlobalKeys`.
5. **Set world keys directly on the server** (`GlobalKeyAdd`/`GlobalKeyRemove` +
   `SendGlobalKeys`): the routed `SetGlobalKey` RPC may not be registered yet at world load.
6. **Destroying a ZDO needs ownership** — `SetOwner(ZDOMan.GetSessionID())` before
   `ZDOMan.DestroyZDO`; never touch zones a peer has loaded.
7. **Restock removes the old copy of everything it respawns** (same prefab within 1 m of a new
   object) — generated rooms are not in the location prefab, so deleting "the location" alone
   doubles camps.
8. **Read keys with `ZInput`, never `UnityEngine.Input`** — the game only uses `ZInput`.
   **Never use `ZNetPeer.m_playerID`** — always 0 on a server; use `Who.PlayerId` (character ZDO).
9. Mono constraints shared with the sibling mods (see ServerGuard's `claude/mono-constraints.md`):
   no `ValueTuple`, no `nameof` on protected members, no `ref bool __result` on void methods,
   reflection for `PlatformUserID`. In-game text stays ASCII.

## Code layout (`src/`)

| Path | What |
|---|---|
| `Blot.csproj` | net48; references the client game DLLs + BepInEx/Jotunn/YamlDotNet from the Gale test profile (`TEST_PROFILE_DIR`), or from the test server when that profile is missing; every build copies `Blot.dll` to the dedicated modded test server and, if it exists, the Gale profile (`plugins/TaegukGaming-Blot/`, delete-before-copy) |
| `BlotPlugin.cs` | Entry: config, Harmony, console command, Update |
| `Core/` | `BlotConfig` (cfg), `YamlIO` (atomic YAML), `Accounts` (peer/host → account), `Net` (routed RPCs) |
| `Data/` | `Models` (state files), `Tables` (`offerings.yaml` / `blessings.yaml`: defaults, server-only load at world start, live reload, 0.3.0 upgrade) |
| `Server/` | `BlotServer` partials: lifecycle + state sync, offerings, blessings (+ 0.2.x reward rollback), rites + vote, jobs (Restock/Regrowth), commands (incl. `blot test`) |
| `Client/` | `BlotClient` (state, lever hover, Alt+Use), `OfferingCapture` (Incinerate transpiler), `BlotGui` + `UiKit` (uGUI windows copying the inventory's look), `BlotCommand` |
| `Integration/` | `ServerGuardBridge` (reflection: `PostDiscord`, `IsStaff`), `Discord` |

Build: `dotnet build -c Release` in `src/`. Sides are decided at runtime (`ZNet.IsServer()` /
local player), so a local world runs both halves in one process.

## Docs index

| Doc | Covers |
|---|---|
| [docs/01-pool-and-rites.md](docs/01-pool-and-rites.md) | Pool vs offered, the two rites, performing a rite, the vote |
| [docs/02-offerings-and-scoring.md](docs/02-offerings-and-scoring.md) | Capture hook, point table by biome, 0-score rules, daily cap |
| [docs/03-blessings.md](docs/03-blessings.md) | World-modifier boosts, online-only timers, rollback |
| [docs/04-rite-gates.md](docs/04-rite-gates.md) | Boss gates of the rites |
| [docs/05-restock-and-regrowth.md](docs/05-restock-and-regrowth.md) | Restock and Regrowth mechanics |
| [docs/10-discord.md](docs/10-discord.md) | Every rite and blessing announced; transport; messages |
| [docs/11-serverguard-integration.md](docs/11-serverguard-integration.md) | ServerGuard API use (Discord, staff) |
| [docs/12-compatibility.md](docs/12-compatibility.md) | Per-mod overlaps and rules |
| [docs/13-architecture.md](docs/13-architecture.md) | Patches, RPCs, data files, config, commands |
| [docs/14-game-code-evidence.md](docs/14-game-code-evidence.md) | Every game fact with its source |
| [docs/15-testing.md](docs/15-testing.md) | In-game test checklist (with `blot test` commands) |
| [docs/development-log.md](docs/development-log.md) | History, decisions, **open decisions** |
| [docs/research/](docs/research/) | Extracted game data: bosses, keys, drops |
| [tools/asset-research/](tools/asset-research/README.md) | UnityPy scripts to re-extract that data after game updates |
| [wiki/](wiki/Home.md) | Player/admin wiki for GitHub (flat pages + `_Sidebar.md`); keep its numbers in step with `Tables.cs` / `BlotConfig.cs` |

Doc numbers 06–09 and 16 belonged to Ragnarök and were removed in 0.3.0; the others keep
their numbers.

## Sibling mods (all under `E:\Valheim Modding`)

| Mod | Relation |
|---|---|
| Valheim-ServerGuard | Optional partner: Discord webhooks, staff list, allow-list (pins Blót's DLL hash) |
| ValheimBiomeLords | Lord trophies scored |
| Dvergr Expanded | Shares the Obliterator (seal ritual) |
| Valheim ServerGuide | Can gate quests on the `blot_rite_*` world keys |
| InterServerPortal | Characters bring items from other worlds (daily cap limits them) |
| valheim-donations | Proposed `valcoin` item tag (scores 0) |

## Working rules

- Verify game behaviour in decompiled code or asset data before designing on it; record the
  source in `docs/14-game-code-evidence.md` or `docs/research/`.
- Record every decision and open question in `docs/development-log.md`.
- Keep the Claude Docs design doc and these files in step.
