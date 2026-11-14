# Game data: bosses, defeat keys and boss drops

Extracted 2026-09-27 from the Steam client's asset bundles with
[`tools/asset-research/find_boss_keys.py`](../../tools/asset-research/find_boss_keys.py) and
[`frozenking_drops.py`](../../tools/asset-research/frozenking_drops.py). These values live in
**asset data** on `Character.m_boss` / `Character.m_defeatSetGlobalKey` / `CharacterDrop.m_drops`,
so they cannot be read from the decompiled code.

## Every character that sets a key or is flagged as a boss

| Prefab | `m_boss` | `m_defeatSetGlobalKey` | Name token |
|---|---|---|---|
| Eikthyr | 1 | `defeated_eikthyr` | `$enemy_eikthyr` |
| gd_king (The Elder) | 1 | `defeated_gdking` | `$enemy_gdking` |
| Bonemass | 1 | `defeated_bonemass` | `$enemy_bonemass` |
| Dragon (Moder) | 1 | `defeated_dragon` | `$enemy_dragon` |
| GoblinKing (Yagluth) | 1 | `defeated_goblinking` | `$enemy_goblinking` |
| SeekerQueen (The Queen) | 1 | `defeated_queen` | `$enemy_seekerqueen` |
| Fader | 1 | `defeated_fader` | `$enemy_fader` |
| **FrozenKing** (Deep North, phase 1) | 1 | `defeated_frozenking` | `$enemy_frozenking` |
| **FrozenKing_p2** (phase 2) | 1 | *(none)* | `$enemy_frozenking` |
| **FrozenKing_p3** (phase 3, final) | 1 | **`defeated_frozenking_p3`** | `$enemy_frozenking_p3` |
| Hive | 1 | `defeated_hive` | `$enemy_hive` |
| TheHive | 1 | *(none)* | `$enemy_thehive` |
| Serpent | 0 | `defeated_serpent` | `$enemy_serpent` |
| Writhan | 0 | `defeated_writhan` | `$enemy_writhan` |
| ElakingMole | 0 | `elakingmole_defeated` | `$enemy_elakingmole` |
| JotunWarrior, JotunWarriorDualWield, JotunWitch | 0 | `jotun_killed` | |
| Frysling | 0 | `killed_frysling` | |
| Troll, Troll_Summoned, Troll_sleeping | 0 | `KilledTroll` | |
| Surtling | 0 | `killed_surtling` | |
| Bat, Bat_Swamp | 0 | `KilledBat` | |
| Skeleton_Hildir (+ `_nochest`) | 0 | `BossHildir1` | |
| Fenring_Cultist_Hildir (+ `_nochest`) | 0 | `BossHildir2` | |
| GoblinBruteBros (+ `_nochest`) | 0 | `BossHildir3` | |

**Consequences for Blót**

- The rite gates use `defeated_gdking` (Restock) and `defeated_goblinking` (Regrowth).
- The Deep North boss is **FrozenKing**, a three-phase fight; the final phase sets
  **`defeated_frozenking_p3`**, phase 1 already sets `defeated_frozenking`. Anyone gating
  something on "beat the game" must name `defeated_frozenking_p3`.
- A rule like "the one `m_boss` key that isn't one of the seven known bosses" is **ambiguous**:
  it matches `defeated_frozenking`, `defeated_frozenking_p3` and `defeated_hive`.
- `defeated_*` also matches non-boss keys (`defeated_serpent`, `defeated_writhan`).
- Elaking is not a boss (no key, not `m_boss`); only its mole form is a mini-boss.

## Boss drops (who drops a trophy)

| Boss | Drops |
|---|---|
| Eikthyr | TrophyEikthyr ×1, HardAntler ×3 |
| The Elder | TrophyTheElder ×1, CryptKey ×1 |
| Bonemass | TrophyBonemass ×1, Wishbone ×1 |
| Moder | TrophyDragonQueen ×1, DragonTear ×10 |
| Yagluth | TrophyGoblinKing ×1, YagluthDrop ×3 |
| The Queen | TrophySeekerQueen ×1, QueenDrop ×5 |
| Fader | TrophyFader ×1, FaderDrop ×5 |
| FrozenKing (p1) | *(nothing)* |
| FrozenKing_p3 | **FrozenKingDrop ×1, CrownJewel ×1 — no trophy** |

All chances are 1.0. The manifest lists 72 `Trophy*` prefabs and none belongs to FrozenKing,
so Blót's Deep North boss offering is the **CrownJewel**.

## Start Temple

The Start Temple has seven boss stones: `BossStone_Eikthyr`, `_TheElder`, `_Bonemass`,
`_DragonQueen`, `_Yagluth`, `_TheQueen`, `_Fader`. There is **no Deep North altar**.
