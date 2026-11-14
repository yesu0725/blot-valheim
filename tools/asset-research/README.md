# Asset research scripts

Python scripts that read Valheim's own asset bundles, so that design facts which live in
**asset data** (not in `assembly_valheim.dll`) are verified rather than remembered.
Re-run them after every Valheim update and diff the output against
[`docs/research/`](../../docs/research/).

Requires Python 3 with [UnityPy](https://github.com/K0lb3/UnityPy) (1.25.3 was used).
Bundles are read from the Steam client install:
`C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim_Data\StreamingAssets\SoftRef\Bundles`
(799 hashed bundle files as of 2026-09-27).

| Script | What it answers | Output | Runtime |
|---|---|---|---|
| `find_boss_keys.py` | Every `Character` with `m_boss` or `m_defeatSetGlobalKey` set | stdout | ~3 min |
| `frozenking_drops.py` | Drop tables of FrozenKing (3 phases) and the seven vanilla bosses | stdout | ~2 min |

`frozenking_drops.py` hard-codes the source bundle hash (`c4210710`). Bundle hashes change
between game builds: take the new hash from `find_boss_keys.py` output first.

How it works: `find_boss_keys.py` checks each serialized file's **type tree** for a field that
only the target class has (`m_defeatSetGlobalKey`), so only matching objects are fully
decoded. Item references are external PPtrs; `frozenking_drops.py` maps each external `CAB-…`
name to the bundle file that contains it, then reads the referenced `GameObject` name.

(0.3.0 removed the item-set and world-modifier scripts with Ragnarök: they served the
Heirloom Kit and the finishers' difficulty choice.)
