# 11 — ServerGuard integration

Blót works alone. When **ServerGuard 2.2+** runs on the server, Blót posts its Discord
announcements through ServerGuard's webhooks and treats ServerGuard staff as Blót admins.

Until 0.3.0 Blót also used ServerGuard's boss-credit event, per-account keys, progress reset
and inventory seal — all for Ragnarök, which is gone. ServerGuard keeps those features for its
own use; Blót no longer calls them.

## Binding (soft, by reflection)

```csharp
var api = Type.GetType("ValheimServerGuard.ServerGuardApi, Valheim-ServerGuard");
bool usable = api != null && (int)api.GetField("ApiVersion").GetValue(null) >= 1;
```

No compile-time reference; `[BepInDependency("com.taeguk.valheim.serverguard", Soft)]` only
orders loading.

## What Blót uses

| API member | Blót use |
|---|---|
| `PostDiscord("public"/"admin", msg)` | All announcements ([10](10-discord.md)) |
| `IsStaff(steamId)` (2.2.0+) | Admin commands are allowed for ServerGuard staff, besides the host and vanilla `adminlist.txt` |
| `ProgressionActive` | Shown in `blot status` only |

## Behaviour of the pair

| Concern | Blót alone | Blót + ServerGuard |
|---|---|---|
| Rite boss gates | World key | World key (ServerGuard keeps the server's set as the union of everyone's progress) |
| Blessing keys | Vanilla sync | Passed through: world-modifier keys are `NeverProgressKeys` |
| Raids | Untouched | Untouched; ServerGuard forces `playerevents`, which Blót never uses |
| Cheated items | Vanilla `m_cheated` flag → 0 points | Same flag ServerGuard's cheat-taint rules read |

## Server config for the pair

- `allowed_mods.yaml`: add Blót's GUID `com.taeguk.valheim.blot` to `required_mods`
  (with `allowUnlisted: false`, the line pins the DLL's SHA-256 — update it after every build).
- `settings.yaml`: add `blot` to `consoleAllowedCommands` for staff.
- Keep `blot_*` out of `progressionKeys`, so Blót's rite keys stay world-wide.
