# 13 — Architecture (as built, v0.4.0)

One DLL (`Blot.dll`) on the dedicated server and every client, built like the sibling mods:
BepInEx 5, HarmonyX, Jotunn, BepInEx.AssemblyPublicizer (`assembly_valheim` publicized), net48.
Jotunn `[NetworkCompatibility(EveryoneMustHaveMod, VersionStrictness.Minor)]` refuses clients
without a matching Blót: offering capture, the Obliterator hover text and the Rite panel run
on the client.

**Sides are decided at runtime**, not at load: server logic runs when `ZNet.instance.IsServer()`
(dedicated or a local world's host), client logic when there is a local player. A local world
runs both halves in one process; routed RPCs to ourselves are handled locally.

## Identity

| Item | Value |
|---|---|
| Name | Blót (`ModName` "Blot", ASCII) — "Cycle of Ragnarök" dropped in 0.3.0 |
| GUID | `com.taeguk.valheim.blot` |
| Plugin class | `Blot.BlotPlugin`, version 0.4.0 |
| Soft deps | ServerGuard (`com.taeguk.valheim.serverguard`) |
| Install folder | `BepInEx/plugins/TaegukGaming-Blot/` |

## Harmony patches

| Side | Target | Kind | File | Purpose |
|---|---|---|---|---|
| Owner client | `Incinerator.Incinerate` | Prefix | `OfferingCapture` | Remember (inventory → incinerator, puller uid) when the burn starts |
| Owner client | `Incinerator.Incinerate` coroutine `MoveNext` | Transpiler | `OfferingCapture` | After the first `Container.GetInventory()`: snapshot → `Blot_Offering` |
| Client | `Incinerator.GetLeverHoverText` | Postfix | `BlotClient` | Pool, rite readiness, daily cap, `[AltPlace + Use] Rites` (the game's own key label) |
| Client | `Switch.Interact` (alt = AltPlace/Left Shift, or Left/Right Alt held, on the Obliterator lever) | Prefix | `BlotClient` | Open the Rite panel instead of burning |
| Client | `Player.TakeInput`, `PlayerController.TakeInput` | Postfix | `BlotGui` | No attacking/looking while the Rite panel is open (plus Jotunn `GUIManager.BlockInput`) |
| Client | `Menu.Update` | Prefix | `BlotGui` | Esc closes the Rite panel instead of opening the game menu |
| Server | `ZoneSystem.GenerateLocationsIfNeeded` | Prefix | `BlotServer` | World loaded: load data, roll back 0.2.x rewards, restore blessings |
| Server | `ZoneSystem.RPC_SetGlobalKey` | Postfix | `BlotServer` | Rite readiness when a gate key appears |
| Server | `ZNet.RPC_CharacterID` | Postfix | `BlotServer` | Send the state to the new player |
| Both | `ZNet.Awake` | Postfix | `Net` | Register every `Blot_*` routed RPC |
| Both | `ZNet.Shutdown` | Prefix | `BlotServer` | Save |

Blessings and rite keys set world keys **directly** on the server (`GlobalKeyAdd` /
`GlobalKeyRemove` + `SendGlobalKeys`), not through the routed `SetGlobalKey` RPC, which
`ZoneSystem.Start` may not have registered yet when the world loads.

## RPCs (all routed, payload `ZPackage`)

| RPC | Direction | Payload |
|---|---|---|
| `Blot_Offering` | owner client → server | Obliterator ZDOID, puller uid, [prefab, stack, flags (1 cheated, 4 valcoin)] |
| `Blot_Command` | client → server | command text (`blot ...`) |
| `Blot_Vote` | client → server | vote id, yes/no |
| `Blot_State` | server → client | version 4, pool, offered, milestone step, rites (name, cost, gate open, blocker), blessings, vote, personal part (your total, cap, used today). Sent when a player's peer is ready, on every change (≤ 1/s) and every 10 s |
| `Blot_Reply` | server → client | command reply text |
| `Blot_Notice` | server → client(s) | centre message + chat line |

## Server data — `BepInEx/config/Blot/<worldUid>/` (YAML, written atomically)

| File | Holds |
|---|---|
| `state.yaml` | pool, offered, milestones granted, active blessings (+ originals), rites announced/performed, log |
| `rites.yaml` | paid rites not finished yet: id, rite, world, waiting time left, targets (zones or locations). See [05](05-restock-and-regrowth.md#restarts-and-crashes-040) |
| `contributions.yaml` | account → name, total offered (`allTime`), daily cap day + used, boss/Lord items already scored at full value |

Global: `BepInEx/config/Blot/offerings.yaml`, `blessings.yaml`. Server-side only: loaded by
`Tables.LoadAll()` when a world starts on this machine (missing files written with defaults,
a pre-0.3.1 `offerings.yaml` upgraded to the full list), then checked every second and reloaded
live (`Tables.CheckForChanges`); a file that doesn't parse keeps the last good table. A client
joining a server never touches them. On `ZNet.Shutdown` the world's state is saved and cleared
from memory, so nothing carries into the next session.

Files a 0.2.x world leaves behind (`credits.yaml`, `titles.yaml`, `pending.yaml`, `stamps*.bin`,
`pending_ragnarok.yaml`, `backups/`, the client's `client/` folder) are no longer read and can
be deleted. Unknown keys in `state.yaml` / `contributions.yaml` are ignored on load and
dropped on the next save.

## Config — `BepInEx/config/com.taeguk.valheim.blot.cfg`

| Section | Keys (defaults) |
|---|---|
| Rites | `restockCost=250`, `restockGate=defeated_gdking`, `regrowthCost=750`, `regrowthGate=defeated_goblinking`, `riteMinContribution=10`, `riteVote=true`, `riteVoteSeconds=120`, `riteVoteCooldownMinutes=10`, `restockSkipLocations=StartTemple,Vendor_BlackForest,Hildir_camp,BogWitch_Camp,Hildir_crypt,Hildir_cave,Hildir_plainsfortress`, `regrowthProtectPrefabs=Player_tombstone`, `occupiedRadius=300`, `maxZdoOpsPerFrame=500` |
| Offerings | `dailyCapEnabled=true`, `dailyCapPoints=200`, `dailyCapResetHour=0`, `dailyCapIncludesBossOfferings=false` |
| Blessings | `milestoneEvery=150`, `onlineOnlyTimers=true` |
| Discord | `discordWebhookUrl=`, `discordWebhookUrlAdmin=`, `preferServerGuard=true` |

A config file from 0.2.x still holds the old `[Finishers]`, `[Ragnarok]` and `[Heritage]`
sections and `ragnarokCost` / `finalBossKey`; BepInEx keeps unknown entries but nothing reads
them.

## Windows (v0.2.1)

The Rite panel and the vote popup are **uGUI panels in the inventory's look**
(`Client/UiKit.cs`), built under Jotunn's `GUIManager.CustomGUIFront` and copied at runtime
from `InventoryGui`: the container panel's background image (`woodpanel_container`, masks
skipped), the container title's text style (headers), the recipe description's style (body),
the weight label's style (small text) and a copy of the **Take all** button for every button.
Panels rebuild when a new `Blot_State` arrives; they can be dragged; Esc closes them. The log
names the copied sprite and font once.

## Commands (`blot ...` in F5, or `/blot ...` in chat)

Decided on the server; admin = a local world's host, vanilla `adminlist.txt`, or ServerGuard
staff (`ServerGuardApi.IsStaff`). Admin commands (except `status`/`log`) are posted to the admin
Discord channel.

| Command | Who | Does |
|---|---|---|
| `blot help` / `blot me` / `blot status` | player | Commands; your total offered and cap; pool, rites and blessings |
| `blot rite restock\|regrowth` | player | Propose a rite (opens the vote) — the Rite panel's Perform button sends this |
| `blot yes` / `blot no` | eligible voter | Vote |
| `blot points add\|set <n>` | admin | Adjust the pool (`add` also counts as offered → milestones) |
| `blot perform <rite> [force]` | admin | Perform now: no vote, nothing taken from the pool; `force` also skips the gate |
| `blot vote cancel` | admin | Close the vote as failed |
| `blot bless <blessing> [minutes]` / `blot bless end <blessing>` | admin | Start / end a blessing |
| `blot reload` / `blot log [n]` | admin | Reload the YAML tables now (they also reload live) / last log lines |

### Test commands (`blot test ...`, admin)

Each runs the same code as the real event.

| Command | Exercises |
|---|---|
| `offer <prefab> [count] [player] [dry]` | Scoring as if burned (points, cap, repeat-boss rule, milestones) |
| `cap reset [player]` | Clear today's cap |
| `bless <b> <min>` / `bless end <b>` / `bless tick <min>` | Start, end (rollback), fast-forward blessing timers |
| `milestone` | Grant the next milestone blessing |
| `vote <rite> [yes\|no\|- ...]` / `vote timeout` | Open a vote with simulated voters; end it |
| `restock\|regrowth [zone\|radius <m>] [dry]` | Run the job around you (default 64 m); you are not treated as "nearby" in a test |
| `discord` | One sample of every announcement, prefixed `[TEST]` |
