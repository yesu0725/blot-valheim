# Blót

A Valheim mod (BepInEx + Jotunn). Every trophy burned in an Obliterator is an offering to the
gods, and offerings fill one pool for the whole server:

- **Blessings**: every 150 points, a timed world boost (XP, drops, carry weight, ...). Timers
  only run while someone is online.
- **Restock** (after The Elder): looted dungeons, camps and other places refill.
- **Regrowth** (after Yagluth): explored land without player buildings grows back.

Performing a rite spends its cost from the pool (the rest stays), and the players who filled
the pool vote on it first.

Needed on the server and on every client.

**How to play and run it:** see the [wiki](https://github.com/yesu0725/blot-valheim/wiki)
(its source is in [`wiki/`](wiki/)).

## Repository

| Folder | What |
|---|---|
| `src/` | The mod (`dotnet build -c Release`; see [`CLAUDE.md`](CLAUDE.md) for the build setup) |
| `docs/` | Design and technical docs |
| `wiki/` | The GitHub wiki pages |
| `Thunderstore files/Blot/` | The Thunderstore package |
| `tools/asset-research/` | Scripts that extract game data |
