# 01 — The pool and the rites

Offerings fill one server-wide **pool**. When the pool can pay for a rite and that rite's
boss has fallen, **a player chooses to perform it** at the Obliterator. Performing a rite
**spends its cost from the pool; whatever is left stays** for the next rite (owner decision
2026-10-02).

There is no cycle and no world reset: Ragnarök was removed in 0.3.0 (owner decision
2026-11-13, see [development-log](development-log.md)). Every counter below only grows,
except the pool.

## Two numbers, not one

| Number | Goes up when | Goes down when | Drives |
|---|---|---|---|
| **Pool** | Points are offered | A rite is performed → pool − cost | Which rites can be paid for |
| **Offered** (the realm's total) | Points are offered | Never | Blessing milestones ([03](03-blessings.md)) |

Each account also has its own **total offered**; it decides who may propose and vote on a
rite. Keeping the pool apart from the totals means spending the pool never costs anyone a
blessing or their vote.

## The rites

| Tier | Rite | Pool cost | Boss gate | Effect |
|---|---|---|---|---|
| I | **Restock** | 250 | The Elder — `defeated_gdking` | Refill looted locations, dungeons, camps ([05](05-restock-and-regrowth.md)) |
| II | **Regrowth** | 750 | Yagluth — `defeated_goblinking` | Regenerate explored zones without player builds ([05](05-restock-and-regrowth.md)) |

All costs and gates are config values ([04](04-rite-gates.md)). The rites are independent:
Regrowth does not need a Restock first.

## Performing a rite

1. The Obliterator's hover text shows the pool and each rite's state:
   `Blot - pool 812 | Restock ready | Regrowth ready`.
2. **AltPlace + Use** on the lever (Left Shift + E by default, the game's own "alt interact";
   Left Alt + E works too) opens the **Rite panel**: each rite with its cost, what blocks it,
   and a Perform button.
3. Perform → confirmation: *"If the vote passes this spends 750 of the pool (812)."*
4. The client sends `blot rite <name>`. The server checks everything (pool ≥ cost, gate,
   the proposer's offerings, no rite or vote already running) and opens a **vote** (below).
5. When the vote passes, the server checks again, then: **pool − cost**, the rite starts, it is
   announced in game and on Discord ([10](10-discord.md)), and the proposer and the tally are
   recorded in the log (`blot log`).

**Who may propose a rite:** an account that has offered at least `riteMinContribution`
(default 10) points in total.

## The rite vote (on by default)

Spending the pool needs the players who filled it to agree. `riteVote = on` (default,
decided 2026-09-27).

| Rule | Default |
|---|---|
| Who votes | Every **online account** that has offered at least `riteMinContribution` (10) points. One vote per account, whichever character. The proposer counts as **yes**. |
| How | A Yes/No popup on each voter's screen; `/blot yes` or `/blot no` in chat; the Rite panel shows the live tally |
| Passes | **Yes from more than half** of the eligible online voters |
| Fails | No majority when `riteVoteSeconds` (120) run out, or enough **no** votes that a majority is impossible |
| Alone | If the proposer is the only eligible voter online (always true on a solo local world), it passes at once |
| Pool | Not touched until the vote passes; a failed vote spends nothing |
| One at a time | Only one vote or rite may run; a proposer whose vote failed waits `riteVoteCooldownMinutes` (10) to propose again |
| Leaving | A voter who disconnects is removed from the count; their cast vote is dropped |

The tally is announced in chat when the vote closes, and a passed vote is part of the rite's
Discord post (`… performed **Regrowth** - vote 5/7`).

## The loop

```
offerings → pool ─┬─ Restock  (pool − 250)
                  └─ Regrowth (pool − 750)
offerings → offered (realm total) → blessing milestones
offerings → each account's total → may propose / vote
```

The pool, the realm total, blessings and the log live in `state.yaml`; each account's total
and daily cap in `contributions.yaml` ([13](13-architecture.md)).
