# 03 — Blessings

Blessings are timed, server-wide world-modifier boosts. One is granted each time
the realm's **total offered** crosses a milestone (default every 150 points). Timers **count down only
while at least one player is online**. Every blessing start and end is **announced on Discord**.

## Mechanism (verified in the decompiled game)

| Step | What happens | Evidence |
|---|---|---|
| 1 | Server stores the admin's current value of the modifier in `state.json` | — |
| 2 | Server calls `ZoneSystem.SetGlobalKey(key, original × multiplier)` | `ZoneSystem.SetGlobalKey(GlobalKeys, float)` |
| 3 | `SendGlobalKeys` pushes the list to every peer; each client runs `GlobalKeyAdd` → `Game.UpdateWorldRates` | `ZoneSystem.cs:720–736`, `Game.cs:1340` |
| 4 | Every second: if `ZNet.GetPeers().Count > 0`, 1 s is taken off the timer; the remaining time is saved | — |
| 5 | Timer 0 → original value restored; announced | — |
| 6 | Every boot: any blessing no longer active is rolled back | — |

Step 6 exists because `GlobalKeyAdd` writes server-option keys into
**`World.m_startingGlobalKeys`** (the world's `.fwl` settings): a crash mid-blessing would
otherwise make it permanent.

With ServerGuard's personal progression on, `SendGlobalKeys` is replaced by a per-peer send,
but world-modifier keys are in ServerGuard's `NeverProgressKeys` and pass through unchanged.

## The blessing table (`blessings.yaml` defaults)

| Blessing | Modifier | Effect | Duration (online) | Evidence |
|---|---|---|---|---|
| Odin's Insight | `SkillGainRate` | XP ×1.5 | 2 h | `Skills.cs:68` multiplies every gain |
| Freyr's Bounty | `ResourceRate` | Drops ×1.5 | 2 h | `Game.ScaleDrops`, used by 15 drop sources |
| Bifrost Hour | `TeleportAll` | Ore and metal through portals | 30 min | read in `Inventory`, `ItemDrop` |
| Valkyrie's Grace | `DeathKeepEquip` | Keep equipped gear on death | 1 h | `Player.cs` |
| Mercy of Hel | `SkillReductionRate` | Death skill loss ×0.5 | 2 h | scalar, live |
| Pack-Mule | `CarryWeightRate` | Carry ×1.5 | 1 h | scalar, live |
| Feast of Valhalla | `FoodRate` | Food lasts ×1.5 (rate ×0.67: the modifier speeds up drain, `Player.cs:2416`) | 2 h | scalar, live |
| Truce of the Gods | `PassiveMobs` | Monsters don't attack | 20 min | `BaseAI`, `MonsterAI`, `SpawnSystem` |

**Milestone order:** XP and Drops alternate at every milestone (the two the design asked for).
Every 3rd milestone instead grants a random one of the other six (configurable list or
`vote`: online players pick from three at the Obliterator within 2 minutes).

**Stacking:** the same blessing again **adds time**, never multiplies twice. Different
blessings run side by side. A HUD buff icon shows each one's time left.

## No permanent blessing (0.3.0)

0.2.x let Ragnarök's finishers make one blessing permanent and set the combat difficulty.
Both went with Ragnarök. A world that ran 0.2.x gets its own modifier values back once, at the
first 0.3.0 boot (`RollBackLegacyRewards`, logged as "Rolled back the 0.2.x …").

## Caveats

- Drops: item types in `m_nonScaledDropTypes`, drops flagged `m_dontScale`, and the stack cap
  (`Game.cs:1281`) are not boosted. Boss trophies are likely unaffected.
- Freyr's Bounty stacks multiplicatively with Biome Lords' Iron Vein (`DropTable.GetDropList` postfix).
- `PlayerEvents` is never used: ServerGuard forces it on for personal raids.
- **Name clash:** Biome Lords also has "Blessings" (permanent, from its pedestals, stored in
  `Player.m_customData`). Blót's in-game label is **"Blót Blessing — Odin's Insight"** etc. so
  players can tell them apart ([open decisions](development-log.md#open-decisions)).

## Discord

Start: *":sparkles: **Odin's Insight** is upon the realm — XP ×1.5 for 2 h of play. Offered by
the realm so far: 450."* End: *":hourglass: **Odin's Insight** has faded."* ([10](10-discord.md))
