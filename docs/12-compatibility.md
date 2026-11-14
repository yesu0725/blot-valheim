# 12 — Compatibility with the sibling mods

Checked 2026-09-27 by listing every Harmony patch target in each project and reading the
overlapping code; trimmed 2026-11-13 when Ragnarök was removed. **No sibling patches
zone/location spawning**, which Restock and Regrowth depend on.

| Mod (path under `E:\Valheim Modding`) | Overlap | Blót rule |
|---|---|---|
| **Dvergr Expanded** (`Dvergr Expanded/src`) | Prefix on `Incinerator.OnIncinerate` (`Companions/IncineratorConversionPatch.cs`) runs the companion seal ritual and returns `false` — it never reaches vanilla's burn | Blót hooks the `Incinerate` coroutine, so rituals never score; wisps/totems are not on the scoring list |
| Dvergr Expanded | Companions live in the world | Regrowth treats a companion as "player presence" and skips the zone |
| **Biome Lords** (`ValheimBiomeLords/Github/BiomeLords`) | 8 Lords, one per biome (`Data/BiomeLordDef.cs`), trophies in `Phase1C/TrophyFactory.cs` | Scored by biome at half the boss value ([02](02-offerings-and-scoring.md)) |
| Biome Lords | Its own permanent "Blessings" | Blót's label is "Blot Blessing - …" ([open decision](development-log.md#open-decisions)) |
| Biome Lords | `DropTable.GetDropList` postfix (Iron Vein) | Stacks with Freyr's Bounty (balance note) |
| Biome Lords | `Player.GetMaxCarryWeight` floor (Featherweight) | Pack-Mule uses `Game.m_carryWeightRate`; higher value wins |
| **ServerGuard** | Allow-list, console gate, cheat taint, Discord | [11](11-serverguard-integration.md) |
| ServerGuard | Build/destroy log on `WearNTear.Destroy` | Blót deletes ZDOs directly, so resets do not flood Discord; one summary per rite |
| **ServerGuide** (`Valheim ServerGuide/src`) | Quests can require global keys | Blót sets `blot_rite_restock` and `blot_rite_regrowth` (world keys) the first time each rite is performed |
| ServerGuide | `Display/CenterToast.cs` is the only writer of the centre message | Blót uses vanilla `MessageHud`; test that CenterToast merges rather than drops them |
| **InterServerPortal** (`InterServerPortal/src`) | Characters bring items from single-player worlds | Cheated items score 0; legit single-player trophies can't be told apart — the daily cap limits them |
| **valheim-donations** (`valheim-donations/valheim-plugin`) | Shop `grant_item` could feed offerings | Proposed: tag granted items `m_customData["valcoin"]`; Blót already scores them 0 (needs a donations change) |

## Shared conventions

- RPC names start with `Blot_`; world keys start with `blot_`.
- In-game text is ASCII (Dvergr Expanded's font finding).
- One DLL for both sides, like ServerGuard; side chosen at runtime (`ZNet.IsServer()` / local player).
