# 15 — In-game test checklist (v0.4.0)

Everything runs on a **copy** of a world. Tick each line as it passes and note the game build.
**Where:** the dedicated modded test server + a Gale test profile (every `dotnet build` in
`src/` copies `Blot.dll` to the server and, when it exists, to the profile named by
`TEST_PROFILE_DIR` in `Blot.csproj`), plus one **local world** pass. Run
`blot ...` in F5 (or `/blot ...` in chat) as an admin: the host on a local world, vanilla
`adminlist.txt`, or ServerGuard staff. Watch the replies, both Discord channels and
`BepInEx/LogOutput.log` on both sides.

ServerGuard has its own checklists (`Valheim-ServerGuard/claude/`); section 6 here covers
the pair. Section 0b is for a world that ran Blót 0.2.x.

## 0. Before the first connect

- [ ] ServerGuard's `allowed_mods.yaml` on the test server pins every DLL hash
      (`allowUnlisted: false`). Add `com.taeguk.valheim.blot|<sha256 of Blot.dll>` and replace the
      ServerGuard line with the current build's hash, or the client is refused. Every rebuild
      changes the hash.
- [ ] Both logs: `Blot 0.4.0 loaded`. No `ValueTuple`, `MissingMethodException`,
      `TypeLoadException` or Harmony errors.
- [ ] Server log: `Blot server active: world ..., pool N, offered N`.
- [ ] On the **server**: `BepInEx/config/Blot/offerings.yaml`, `blessings.yaml` and
      `Blot/<worldUid>/state.yaml` exist. Server log: `offerings.yaml loaded: 82 items` (or
      `upgraded to the full list (+59 items)` for a 0.3.0 file, which is rewritten with comments).
- [ ] On a **client that only joined the server**, a fresh profile gets no `config/Blot/` folder.

## 0a. Live offering list

- [ ] Server: delete the `TrophyBoar` line in `offerings.yaml` and save. Within ~2 s the log says
      `offerings.yaml loaded: 81 items`; burning a Boar Trophy scores 0 ("ignore").
- [ ] Add `  Wood: { points: 2, kind: item }`, save; burning 3 Wood scores +6.
- [ ] Break the file (remove a `}`), save: log, `blot log` and admin Discord show
      `offerings.yaml has a mistake and was NOT loaded`; Wood still scores 2. Fix it again.
- [ ] Edit the **client's** own `offerings.yaml` (e.g. Wood 50) and join the server: Wood still
      scores 2.
- [ ] Delete the server's `offerings.yaml`: within ~2 s it is written again with the defaults.
- [ ] Host a local world on the client: the client's own list and a separate
      `config/Blot/<localWorldUid>/` record are used; then join the server: `/blot me` shows the
      server's numbers, not the local world's.
- [ ] A client without Blót, or with 0.2.x, is refused by Jotunn's version check.

## 0b. Upgrading a world that ran 0.2.x

- [ ] Placed Heritage Stones are gone once their area loads (server log
      `Destroyed invalid prefab ZDO`); nothing else near them changed.
- [ ] If an admin had set `blot permanent` / `blot difficulty`: server log `Rolled back the 0.2.x …`;
      the world modifiers are the server's own again. Otherwise no such line.
- [ ] `blot status`: pool and offered as before, no cycle, no finishers line.
- [ ] `blot me`: offered = the old "all cycles" number.
- [ ] `blot rite ragnarok`, `blot title`, `blot choose`, `blot kit` → usage / unknown-command replies.

## 1. Offerings

| ✓ | Test | Pass when |
|---|---|---|
| [ ] | Burn 3 normal trophies at an Obliterator | Centre message `+3`; `blot me` 3; `blot status` pool/offered 3 |
| [ ] | Burn `TrophyEikthyr` twice | First copy 10, second 1 (and 1 forever after for that account) |
| [ ] | Burn a console-spawned trophy (`spawn TrophyBoar`, devcommands) | 0 points ("cheated") |
| [ ] | Burn wood / stone | 0 points, burns normally |
| [ ] | `blot test offer TrophyDeer 250` | Points stop at the cap; "sated" message on a real burn afterwards |
| [ ] | `blot test cap reset` | Cap usable again |
| [ ] | Second player pulls the lever of an Obliterator **you** own (ZDO owner) | Points go to the puller |
| [ ] | Dvergr Expanded companion seal ritual | Nothing scored |
| [ ] | Hover the lever | Pool, rite states, `Your offerings today: x/200`, `[Left Shift + E] Rites` |

## 2. Blessings

| ✓ | Test | Pass when |
|---|---|---|
| [ ] | `blot points add 150` | Milestone 1: Odin's Insight starts; centre message + Discord |
| [ ] | Gain skill XP | Visibly faster (`skillgainrate 150` in the world modifiers) |
| [ ] | `blot test bless tick 120` | It ends; key restored; "has faded" + Discord |
| [ ] | `blot test bless truce 5` (any spelling: `truce_of_gods`, `Truce of the Gods`) | Notice + Discord; monsters passive; ends after 5 min online |
| [ ] | Everyone logs out 10 min during a blessing | Time left unchanged on return |
| [ ] | Kill the server process mid-blessing, restart | Blessing still running with its time; after it ends the original value is back (check the `.fwl` modifiers too) |
| [ ] | Same blessing twice | Time added, multiplier not doubled |
| [ ] | `blot test milestone` x3 | XP, Drops, then a random one |

## 3. Rites, votes and gates

| ✓ | Test | Pass when |
|---|---|---|
| [ ] | `blot status` on a fresh world | Restock/Regrowth "boss has not fallen"; only those two rites |
| [ ] | `setkey defeated_gdking` + `blot points add 300` | "The gods will accept a Restock rite" (chat + Discord), once |
| [ ] | Left Shift + E (or Left Alt + E) on the lever | Rite panel opens with Restock and Regrowth only; cursor free; you do not swing your weapon |
| [ ] | Look of the Rite panel (open a chest next to it to compare) | Same wood panel, title font/size as a chest's name, body text like a recipe description, buttons like "Take all"; log line `Blot panels copy the inventory background '…'` |
| [ ] | Drag the panel; press Esc | Moves; Esc closes it without opening the game menu |
| [ ] | Perform → Confirm, alone, pool 400 | Passes at once; pool 400 → 150 (only the cost); Discord post; Restock runs |
| [ ] | `blot test vote restock no no` | Fails (majority impossible); pool untouched; proposer cooldown |
| [ ] | `blot test vote restock yes yes -` | Passes (3/4) |
| [ ] | `blot test vote restock - - -` then `blot test vote timeout` | Fails on time |
| [ ] | Two real clients, one with < 10 points offered | Only the contributor sees the vote popup / may vote |
| [ ] | A voter disconnects mid-vote | Not counted any more |

## 4. Restock and Regrowth

Do these near a dungeon or camp you have looted. Run the dry runs first.

| ✓ | Test | Pass when |
|---|---|---|
| [ ] | `blot test restock radius 200 dry` | Report: places found / skipped |
| [ ] | The goblin camp that doubled in 0.2.2: `blot test restock radius 200` near it | Report "N leftover duplicate(s) removed"; one camp again, one set of goblins |
| [ ] | Restock the same camp twice in a row | Second report: duplicates removed ≈ number of camp objects, nothing doubled; goblin count unchanged |
| [ ] | Loot a camp/dungeon, stand in it, `blot test restock radius 200` (not dry) | Report in chat; chests refilled, pickables and mobs back while you watch; dungeon interior intact and enterable |
| [ ] | Full rite while standing at the Obliterator (`blot perform restock`), then walk away from a looted place 300 m+ | Report says N near players wait; within ~30 s of leaving, that place refills; final admin post counts it |
| [ ] | Place a workbench next to a looted camp, restock | Camp skipped ("player builds") |
| [ ] | `blot test regrowth radius 150 dry` | Zones counted; zones near your build skipped |
| [ ] | `blot test regrowth radius 150`, leave, return | Trees, rocks and ore back; terrain edits outside builds gone; builds + 1 zone around them untouched |
| [ ] | Mined copper/tin deposits in a regrown zone | Back or not — note which (vegetation vs location objects) |
| [ ] | Full-world rite on the copy (`blot perform restock` / `regrowth`) | Server does not hitch; Discord totals; time in the admin post |

## 5. Commands and Discord

- [ ] `blot help` lists only the 0.3.0 commands (no ragnarok, title, kit, choose, permanent, difficulty).
- [ ] `blot test discord` → 8 public + 1 admin `[TEST]` posts (ServerGuard webhooks when present, Blót's own otherwise).
- [ ] Non-admin `blot points add 5` → refused.

## 6. With ServerGuard

- [ ] Server log `ServerGuard API found: Discord posts and staff checks go through ServerGuard.`
- [ ] ServerGuard moderator (not in adminlist.txt) can run `blot points add 1`.
- [ ] Rite and blessing posts arrive through ServerGuard's webhooks.

## 7. Restarts (0.4.0, in-game test pending)

- [ ] `blot perform restock` while standing in a looted crypt, restart the server, walk away: the
      log says `Resuming Restock rite`, the crypt refills about a minute after start, no second
      "performed" announcement.
- [ ] Same with Regrowth; build in one waiting zone before leaving it: that zone is kept.
- [ ] Kill the server process during a waiting rite (no save): the rite resumes.
- [ ] A rite still waiting while players are connected for several autosaves: the zone near a
      player keeps its mark (restart, it is still pending).

## Open verification

- Location names in `restockSkipLocations` (`Vendor_BlackForest`, `Hildir_*`, `BogWitch_Camp`)
  are from memory: check the Restock log for what it skipped.
