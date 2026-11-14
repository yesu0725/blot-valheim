## 0.3.0 (unreleased)

- Ragnarok is gone, and with it the Heritage Stone, finishers, the Heirloom Kit, Lifthrasir
  titles, the Day 1 reset and the finishers' permanent blessing and difficulty choice. The mod
  is now just "Blot": offerings, blessings, Restock and Regrowth.
- Offered points no longer reset: your total and the realm's total only grow, and a boss or
  Lord trophy scores full value once per player, ever.
- A world that ran 0.2.x: placed Heritage Stones disappear (materials are not refunded); a
  permanent blessing or difficulty set by an admin is rolled back once.

## 0.2.3 (unreleased)

- Restock no longer doubles camps: pieces of generated rooms (goblin camps, dungeons) are
  replaced, not added to; places that already doubled are cleaned on the next Restock. Camp
  creatures that wandered off are cleared first so spawners do not add to them.
- The Blot windows use the chest's wood panel (it came out yellow in 0.2.2).
- Waking a Heritage Stone plays a rune glow and sound; it glows only while awake.

## 0.2.2 (unreleased)

- The builder can wake their Heritage Stone on a dedicated server (the server never knew the
  player's id).
- The Blot windows have the inventory's solid wood panel behind them instead of a transparent one.

## 0.2.1 (unreleased)

- **Heritage Stone**: it is solid again, can be used (E to wake it) and removed with the hammer
  (its colliders were stripped). Recipe: 20 black marble, 5 thunderstone and the Deep North
  boss's trophy (the game has none yet, so Fader's). Building or waking one needs every
  vanilla boss defeated - your own ServerGuard progress when personal progression is on.
- **Rite panel, vote and kit windows** now use the game's inventory look: its panel, fonts and
  buttons. Draggable; Esc closes them.

## 0.2.0 (unreleased)

- **Finishers' choice**: during the Ragnarok countdown the cycle's finishers vote for the next
  world's **permanent blessing** (one at a time, kept the whole cycle, or keep the current one)
  and its **combat difficulty** (the game's Very Easy ... Very Hard world modifier). Rite panel or
  `blot choose`. Admins: `blot permanent`, `blot difficulty`, `blot choices`.
- A rite now spends only its cost from the pool; the rest stays.
- Restock refills places near players once they leave instead of skipping them.
- The Rite panel opens with the game's alt-interact key (Left Shift + E) and with Alt + E.
- Blessing names in commands are forgiving (`truce`, `truce_of_gods`, "Truce of the Gods").

## 0.1.0 (unreleased)

- First build: offerings and scoring with a daily cap, timed blessings, the Restock / Regrowth /
  Ragnarok rites with a vote, finishers and Lifthrasir titles, the finisher penalty and Heirloom
  Kits, Heritage Stones, Day 1 after Ragnarok, Discord announcements, `blot` commands and
  `blot test` helpers. Works alone or with ServerGuard 2.2.0.
