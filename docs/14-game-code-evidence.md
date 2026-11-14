# 14 — Game code evidence

Every design claim that depends on how Valheim works, with its source. Code references are to
the dedicated server's `assembly_valheim.dll` **dated 2026-09-26**, decompiled with ilspycmd 8.2
(`ilspycmd -p -o <dir> assembly_valheim.dll`). Asset facts come from the client's bundles via
[`tools/asset-research`](../tools/asset-research/README.md). Re-verify after game updates.

## Offerings

| Fact | Where |
|---|---|
| The burn runs on the Obliterator's ZDO **owner** (a client), inside a coroutine | `Incinerator.RPC_RequestIncinerate`, `Incinerator.Incinerate` |
| Conversions remove items before `inventory.RemoveAll()` | `Incinerator.Incinerate` |
| Items carry a vanilla cheat flag | `ItemDrop.ItemData.m_cheated` (`ItemDrop.cs:447`) |
| FrozenKing = Deep North boss, final key `defeated_frozenking_p3`, no trophy (its offering is the CrownJewel) | asset data → [research/game-bosses-and-keys.md](research/game-bosses-and-keys.md) |

## Blessings

| Fact | Where |
|---|---|
| World modifiers are `GlobalKeys` < `NonServerOption` | `GlobalKeys.cs` |
| Adding a key re-runs `Game.UpdateWorldRates` and, for server options, writes `World.m_startingGlobalKeys` | `ZoneSystem.GlobalKeyAdd` (`ZoneSystem.cs:737`) |
| Key list is broadcast to peers, who rebuild rates | `ZoneSystem.SendGlobalKeys` / `RPC_GlobalKeys` (`:720–736`) |
| XP multiplier | `Skills.cs:68` (`m_increseStep * factor * Game.m_skillGainRate`) |
| Scalar modifiers are percent (`skillgainrate 150` = x1.5); `FoodRate` speeds up food DRAIN | `Game.UpdateWorldRates` (`Game.cs:1340–1390`), `Player.cs:2416` |
| Drop multiplier, excluded types, stack cap | `Game.ScaleDrops` (`Game.cs:1264–1310`), `m_nonScaledDropTypes` |

## Resets

| Fact | Where |
|---|---|
| Server-only generation flag per zone, saved | `ZoneSystem.m_generatedZones`, `Save`/`Load` |
| Clients never generate zones | `ZoneSystem.PokeLocalZone` (`SpawnMode.Client` unless server) |
| Location proxy stores location + seed | `LocationProxy.SetLocation` |
| Deterministic location seed | `ZoneSystem.PlaceLocations` |
| ZDOs can only be destroyed by their owner | `ZDOMan.DestroyZDO` (`ZDOMan.cs:978`) |
| World saves are chunked in this build | `ZDOMan.SaveChunks` / `LoadChunks` |

## Client input and UI

| Fact | Where |
|---|---|
| The game reads keys only through `ZInput` (never `UnityEngine.Input`); use `ZInput.GetKey/GetKeyDown` | every `ZInput.GetKey*` call in the decompiled code |
| "Alt" interact = the `AltPlace` button (Left Shift by default) | `Player.cs:900` |
| `ZNetPeer.m_playerID` is never set: the server registers the `PlayerID` RPC (`ZNet.cs:1081`) but nothing invokes it → read a player's id from their character ZDO (`ZDOVars.s_playerID`, `Player.GetPlayerID`) | `ZNet.cs:2084`, `Player.cs:752` |
| Inventory UI styles: `InventoryGui.m_containerName`, `m_recipeDecription`, `m_weight` (TMP), `m_takeAllButton`, panels `m_container` / `m_player` | `InventoryGui.cs:58–206` |

## Server start-up and world keys

| Fact | Where |
|---|---|
| Routed `SetGlobalKey` is registered in `ZoneSystem.Start`; the world loads in `ZNet.Start` (order not guaranteed) → set keys with `GlobalKeyAdd` + `SendGlobalKeys` directly | `ZoneSystem.cs:690–703`, `ZNet.cs:427–439` |
| Server world load order: `LoadWorld` → `AltBiomeWorldData.VerifyBiomeData` → `GenerateLocationsIfNeeded` (Blót's boot hook) | `ZNet.ServerLoadWorld` (`ZNet.cs:446–463`) |
| `ZNet.IsDedicated()` is `return true` in the server build | `ZNet.cs:2312` |
| An object whose prefab no longer exists is destroyed by the server when its zone loads ("Destroyed invalid prefab ZDO") — so removing a piece from a mod removes the placed copies | `ZNetScene.CreateObject` (`ZNetScene.cs:88–100`), caller `:215–235` |

The Ragnarök, finisher, title and Heritage Stone evidence (seed handshake, terrain clamp, day
number, spawn points, attacker flags, item sets, nameplates…) was removed with those features
in 0.3.0.
