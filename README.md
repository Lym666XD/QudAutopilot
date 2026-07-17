# Qud Autopilot

Safety-first, opt-in automation and quality-of-life tools for Caves of Qud.

Version: `0.1.0 Beta`

## Beta notice

This is an early public test build. Some features have not yet been fully tested. Back up important saves before first use and report unexpected behavior with the relevant log lines.

The mod does not add save-required custom objects, parts, effects, abilities, game systems, or blueprints. Runtime helpers are designed to fail closed instead of guessing. Completed vanilla item, trade, liquid, repair, recharge, recipe, appearance, and journal changes remain real.

The source compiles against the Caves of Qud Steam build installed on 2026-07-16 (Steam build ID `24054858`). The subscribed Workshop artifact still needs broader gameplay and compatibility testing.

## Main features

- Rule-driven autoget, Nearby Pickup, and Zone Pickup.
- Exact-blueprint disassembly allowlist with readable descending JSON ordering.
- One-key Trade auto-marking with exact buy/sell blueprints and live vanilla `Treat as Scrap`; it never confirms the final Offer.
- Optional vendor repair and recharge helpers.
- Reload and power-cell maintenance.
- Separate confirmed `Eject ammunition...` and `Eject power cells...` actions.
- Tidy Pack for classified ordinary liquids plus vanilla Safe Stack.
- Local item and blueprint information, importance markers, journal helpers, and cooking hints.
- A display-only current parasang marker in the modern status bar.
- A base-game-only character appearance editor with preview, strict validation, and an external first-appearance restore point.
- Mass Psychometry confirmation, message filters, autoexplore preparation, and conservative Auto-dig assistance.

## Important safety boundaries

- Ammunition and power-cell ejection never empty, pour, drain, or transfer liquid. Any target or payload holding liquid is skipped, including neutron flux and modded liquids.
- Tidy Pack does not move dangerous, special, mixed, unknown, replaced, or modded liquids.
- External JSON rules cannot bypass hard safety checks for liquids, important or quest items, identification, ownership, equipment, holders, or action context.
- Object-changing operations submit original game actions and stop on the first uncertain failure. Earlier completed vanilla results are not rewritten or rolled back.
- The appearance editor writes only validated base-game tiles and vanilla Render fields. Its first safe baseline is stored externally and retained for repeatable restoration.
- Automatic trade confirmation, automatic combat, ammo recovery, mixed-liquid merging, and global faction or hostility changes are not included.

## First start

1. Enable scripting mods when Caves of Qud asks.
2. Bind `QudAutopilot_OpenMenu` in Key Mapping.
3. Open the Qud Autopilot menu and enable only the features you want.
4. Keep the Beta logging options enabled when reproducing a problem.

`QudAutopilot_RunSell` is the preserved ID of the optional Trade-layer shortcut. Despite the legacy ID, one press now marks both exact buy matches on the merchant side and exact sell matches plus live vanilla `Treat as Scrap` on the player side.

## Configuration

Packaged JSON files under `Config/rules/` are read-only templates. Mutable rules, settings, appearance baselines, logs, migration backups, and per-save indexes are stored under Caves of Qud's Local data directory, not inside the Workshop installation.

Invalid or unknown configuration pauses only the affected feature and preserves the original file for diagnosis.

The external Qud Autopilot log rotates at approximately 4 MiB and retains three archives. Warning, error, exception, forced, multiline, and long diagnostic entries are never duplicate-suppressed.

## Documentation

- `Docs/UserGuide.md` - detailed player guide in menu order.
- `Docs/Uninstall.md` - save-safe disable and removal procedure.
- `Config/README.md` - configuration and Local-data layout.
- `CHANGELOG.md` - release notes.

## Uninstall

Use `Notes / safety -> Prepare uninstall` before disabling or removing the mod. If an appearance baseline exists, the helper asks whether to restore it or keep the current vanilla appearance. Test physical removal on a copied save first. Other vanilla changes that already occurred are not automatically reversed.

## Feedback

Include the game build, enabled mods, action performed, expected and actual behavior, and relevant Qud Autopilot log lines. Never test a new automation path for the first time on your only long-term save.
