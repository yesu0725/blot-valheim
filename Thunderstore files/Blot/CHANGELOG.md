## 0.4.0 (2026-12-27)

- **Rites survive a server restart.** Places and zones a Restock or Regrowth rite was still
  waiting on are remembered and finished after the server comes back, with every protection
  checked again. Before, they were lost and the points stayed spent.
- If the server crashes and the world goes back to an older save, the unfinished rite is applied
  to that world again. A place or zone the save already holds as done is not done twice.
- A vote that is open at a restart is not kept (nothing has been spent yet).
- Not yet tested in game with players.

## 0.3.2 (2026-12-27)

- **Valheim 1.0.32:** the Restock rite failed on the new game version. It works again, and the
  same build still runs on servers that have not updated yet.
- **Regrowth** checks again before it renews a zone that was waiting for players to leave.
  Anything built, tamed or left in a tombstone there in the meantime is now safe.
- **Restock** waits for a tombstone inside a place to be collected before refilling it, and
  leaves places with tamed creatures alone.
- The server checks offering reports and message senders more strictly.

## 0.3.1 (2026-11-15)

- **The offering list is now a file you can edit live.** `offerings.yaml` lists every item
  that scores and its points, every creature trophy included. Add, remove or re-price items
  any time: the server picks up the saved file within a few seconds, with no restart and no
  command. `blessings.yaml` works the same way.
- A file with a mistake in it is ignored: the server keeps the last good list and reports the
  error in its log, in `blot log` and on the admin Discord channel.
- On a dedicated server only the server's list counts. Players' games no longer create these
  files just by joining a server; a player's own copy is only used for worlds they host.
- Trophies from other mods no longer score 1 point on their own: list them in
  `offerings.yaml`, or set `defaultTrophyPoints: 1`. An existing `offerings.yaml` is upgraded
  to the full list on the first start, so the game's own trophies score as before.

## 0.3.0 (2026-11-14)

First public release.

- **Offerings:** trophies burned in any Obliterator score points for the server's shared pool
  and for the player who pulled the lever. Boss and Biome Lord trophies are worth full value
  once per player; a daily limit (200 points) stops farming.
- **Blessings:** every 150 points the realm offers starts a timed boost for everyone (XP,
  drops, carry weight, food, portals and more). Timers only run while someone is online.
- **Rites:** after a vote of the players who filled the pool, spend pool points on
  **Restock** (250, after The Elder: looted places refill) or **Regrowth** (750, after
  Yagluth: explored land without player builds grows back).
- Lever hover text and a Rite panel (Left Shift + E on the lever), `blot` commands for
  players and admins, Discord announcements, and optional ServerGuard support.
