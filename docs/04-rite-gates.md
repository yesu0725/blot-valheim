# 04 — Rite gates

A rite is available when the pool covers its cost **and** its boss has been defeated.

| Rite | Gate key (default, config `restockGate` / `regrowthGate`) | Boss |
|---|---|---|
| Restock | `defeated_gdking` | The Elder |
| Regrowth | `defeated_goblinking` | Yagluth |

"Defeated" = the **world** key is set. The server's key set is the union of all players'
progress even with ServerGuard's personal keys on, so the gate is "someone on the server beat
it". An empty gate key means no gate.

Gates are re-checked whenever a client sets a world key (`ZoneSystem.RPC_SetGlobalKey`
postfix), so "The gods will accept a … rite" is announced as soon as the boss falls and the
pool can pay.

Boss key names come from the asset scan in
[research/game-bosses-and-keys.md](research/game-bosses-and-keys.md).

## Local world or dedicated server

Blót tells them apart with the headless test (`SystemInfo.graphicsDeviceType == Null`).
`ZNet.IsDedicated()` is **not** usable: in the dedicated-server build it is hard-coded to
`return true` (`ZNet.cs:2312`). Today this only changes `blot status` and the log line at
load.
