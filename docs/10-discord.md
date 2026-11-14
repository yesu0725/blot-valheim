# 10 — Discord announcements

**Every rite and every blessing is announced on Discord.** Blót posts through ServerGuard's
webhooks when ServerGuard 2.2+ is present, and through its own webhooks otherwise.

## Transport

| Situation | Transport |
|---|---|
| ServerGuard 2.2+ loaded on the server | `ServerGuardApi.PostDiscord(channel, message)` — reuses ServerGuard's `discordWebhookUrl` / `discordWebhookUrlAdmin` |
| No ServerGuard (or API returns `false`) | Blót's own `discordWebhookUrl` / `discordWebhookUrlAdmin` in `com.taeguk.valheim.blot.cfg` |
| Local world | Same rule; nothing is posted if no webhook is configured |

Posting is fire-and-forget on a background task, like ServerGuard; a failed post is logged,
never retried in a loop. Messages are truncated at 1900 characters.

## Public channel

| Event | Message |
|---|---|
| Blessing starts | `:sparkles: **Odin's Insight** is upon the realm - XP x1.5 for 2 h of play. Offered by the realm so far: 450.` |
| Blessing ends | `:hourglass: **Odin's Insight** has faded.` |
| Rite ready (once per pool fill) | `:crystal_ball: The gods will accept a **Regrowth** rite (pool 812).` |
| Rite vote opened | `:ballot_box: **Alice** proposes **Restock** (250 of the pool's 312). Online contributors have 2 min to vote.` |
| Rite vote failed | `:x: The **Restock** proposal failed (2 yes / 5 eligible). The pool is untouched.` |
| Restock performed | `:scroll: **Alice** performed **Restock** - vote 4/5 (250 spent, pool 62 left). Looted places refill.` |
| Restock done | `:classical_building: Restock complete: 214 places refilled.` |
| Regrowth performed / done | `:herb: **Bob** performed **Regrowth** (750 spent, pool 30 left).` / `…1,284 zones renewed.` |

Rites and blessings use real player names; staff are **not** hidden here (unlike ServerGuard's
join/leave posts) because performing a rite is a public act.

## Admin channel

- Rite start/finish with counts and timings (objects deleted, zones skipped/queued).
- Errors: a rite aborted.
- Admin commands used (`blot points`, `blot perform`, `blot bless`, …; not `status`/`log`).
