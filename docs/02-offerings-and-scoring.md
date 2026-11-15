# 02 — Offerings and scoring

Every item burned in an Obliterator is scored on the server and credited to the offering
**account** (Steam/Xbox ID). Boss offerings score by **biome**: Eikthyr (Meadows) is worth the
least, the Deep North boss the most. An **anti-farm daily cap is on by default**.

## Capture

Vanilla runs the burn on whichever client **owns** the Obliterator's world object, not on the
server (`Incinerator.Incinerate` proceeds only if `IsOwner()`). So:

1. **Client:** a Harmony transpiler on the `Incinerator.Incinerate` coroutine (`MoveNext`)
   snapshots the container **before** the conversion step — conversions remove items before
   `inventory.RemoveAll()`.
2. **Client → server:** `Blot_Offering(incineratorZdoId, [prefab, stack, flags]…)`.
3. **Server checks:** the Obliterator ZDO exists and is within 10 m of the sender; the sender
   maps to a platform account.
4. **Server scores** each stack (below), applies the daily cap, adds to pool + offered +
   the account's contribution, then runs milestone and rite-readiness checks.

The hook is the coroutine, **not** `Incinerator.OnIncinerate`: Dvergr Expanded's companion
seal ritual prefixes `OnIncinerate` and never reaches the coroutine, so rituals never score.

## Items that always score 0

| Item | Detected by |
|---|---|
| Cheated items (console `spawn`, `itemset`, cheated materials, damage > 10000) | vanilla `ItemData.m_cheated` (`ItemDrop.cs:447`) |
| Donation-shop items | `m_customData["valcoin"]` — needs the valheim-donations change ([12](12-compatibility.md)) |
| Anything not listed in `offerings.yaml` (unless `defaultTrophyPoints` > 0 and it is a `Trophy*`) | burns normally, 0 points |

## The table is server-side and live (0.3.1)

- `offerings.yaml` holds the **whole** list (82 default items), written by hand-formatted
  `Tables.RenderOfferings` with one flow-mapping line per item and comments per section.
  Unlisted items score 0; `defaultTrophyPoints` (default 0) can still give unlisted `Trophy*`
  items a value.
- **Server-only.** `Tables.LoadAll()` runs in `BlotServer.OnWorldLoaded`, never at plugin
  load, so a client that only joins servers neither writes nor reads the files. The client's
  `OfferingCapture` sends every burned item; the server scores against its own table.
- **Live.** `BlotServer.Tick` calls `Tables.CheckForChanges()` every second; a file is reloaded
  once its write time has stayed the same for one check. A parse error keeps the last good
  table and is reported to the log, the Blot log and the admin Discord. A missing file is
  rewritten with the defaults.
- **Upgrade.** A file without `version: 2` (0.3.0 and older) gets the missing default items,
  `defaultTrophyPoints` 1 becomes 0, and the file is rewritten.

## Point table (`offerings.yaml` defaults)

### Bosses and Biome Lords — by biome

| # | Biome | Boss | Offering item | Points | Biome Lord trophy | Points |
|---|---|---|---|---|---|---|
| 1 | Meadows | Eikthyr | `TrophyEikthyr` | **10** | `TrophyNeckLord` | 5 |
| 2 | Black Forest | The Elder | `TrophyTheElder` | **20** | `TrophyGreydwarfShamanLord` | 10 |
| 3 | Swamp | Bonemass | `TrophyBonemass` | **35** | `TrophyDraugrEliteLord` | 18 |
| 4 | Mountain | Moder | `TrophyDragonQueen` | **50** | `TrophyFenringLord` | 25 |
| 5 | Plains | Yagluth | `TrophyGoblinKing` | **70** | `TrophyLoxLord` | 35 |
| 6 | Mistlands | The Queen | `TrophySeekerQueen` | **95** | `TrophySeekerLord` | 48 |
| 7 | Ashlands | Fader | `TrophyFader` | **125** | `TrophyFallerValkyrieLord` | 63 |
| 8 | Deep North | FrozenKing | `CrownJewel` *(no trophy exists)* | **160** | `TrophyGammeltrollLord` | 80 |

- Boss items: verified drops in [research/game-bosses-and-keys.md](research/game-bosses-and-keys.md).
  FrozenKing_p3 drops `FrozenKingDrop` + `CrownJewel`, no trophy.
- Lord trophies: `BiomeLords/Phase1C/TrophyFactory.cs`; worth half the boss of the same biome.
- **Once per boss/Lord per account** at full value (ever, since 0.3.0 — there is no cycle to
  reset it); further copies score 1.

### Everything else

| Class | Points | Examples |
|---|---|---|
| Normal creature trophy | 1 | The other 59 of the game's 72 `Trophy*` prefabs, each listed (0.3.1) |
| Rare trophy | 5 | `TrophySkeletonHildir`, `TrophyCultist_Hildir`, `TrophyGoblinBruteBrosBrute`, `TrophyGoblinBruteBrosShaman`, `TrophyJotunWarrior`, `TrophyJotunWitch` |
| Custom items | per item | e.g. `DragonEgg` 15 |

## Daily cap (on by default)

| Setting | Default | Meaning |
|---|---|---|
| `dailyCapEnabled` | `true` | Anti-farm cap per account |
| `dailyCapPoints` | `200` | Points an account can score per day |
| `dailyCapResetHour` | `0` | Server-local hour the day rolls over |
| `dailyCapIncludesBossOfferings` | `false` | Boss/Lord full-value offerings ignore the cap (they're already once per account) |

- Items over the cap still burn (vanilla behaviour) but score **0**. The offerer gets a
  centre message: *"The gods are sated today. 0 of 14 points counted."*
- The Obliterator hover text shows the viewer's remaining cap: `Your offerings today: 180/200`.
- The cap is per account, so alternate characters share it.

## Where it is shown

- Obliterator hover: pool, rite readiness, your daily cap.
- Chat + centre message on blessing milestones and rites; Discord for rites and blessings ([10](10-discord.md)).
- `blot status` and `/blot me` (player: your total offered and today's cap).
