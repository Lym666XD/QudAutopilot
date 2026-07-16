# Qud Autopilot

Safety-first, opt-in automation and quality-of-life tools for Caves of Qud.

Version: `0.1.0 Beta`

## Beta notice

This is an early public test build. Back up important saves before first use. Most automation is disabled on a fresh install, and risky or ambiguous targets are skipped rather than guessed.

The source compiles against the Caves of Qud Steam build installed on 2026-07-16 (Steam build ID `24054858`). The subscribed Workshop artifact still needs broader gameplay and compatibility testing.

## Main features

- Rule-driven autoget, Nearby Pickup, Zone Pickup, buying, and selling.
- Trade helpers select candidates but never confirm the final offer.
- Optional vendor repair/recharge helpers, disabled by default.
- Reload and power-cell maintenance.
- Separate, confirmed `Eject ammunition...` and `Eject power cells...` actions.
- Tidy Pack for classified ordinary liquids plus vanilla Safe Stack.
- Local item/blueprint information, importance markers, journal helpers, Mass Psychometry confirmation, message filters, autoexplore preparation, and conservative Auto-dig assistance.

## Important safety boundaries

- Ammunition and power-cell ejection never pour, drain, or transfer liquid. Any target or contained payload holding liquid is skipped, including neutron flux and modded liquids.
- Tidy Pack does not move dangerous, special, mixed, unknown, or modded liquids.
- External JSON rules cannot bypass hard safety checks for liquid, important or quest items, identification, ownership, equipment, or object context.
- Object-changing operations submit original game actions and stop on the first uncertain failure. Earlier completed vanilla results are not rewritten or rolled back.
- Automatic trade confirmation, automatic combat, ammo recovery, mixed-liquid merging, and global faction or hostility changes are not included.

## First start

1. Enable scripting mods when Caves of Qud asks.
2. Bind `QudAutopilot_OpenMenu` in Key Mapping.
3. Open the Qud Autopilot menu and enable only the modules you want.
4. Keep the Beta log options enabled while reporting a problem.

`QudAutopilot_RunSell` is an optional Trade-layer shortcut. Most actions are available through the Qud Autopilot menu.

## Configuration

Packaged JSON files under `Config/rules/` are templates. Mutable rules, settings, logs, migration backups, and per-save indexes are stored under Caves of Qud's Local data directory, not inside the Workshop installation.

Invalid or unknown configuration pauses only the affected feature and preserves the original file for diagnosis.

The external Qud Autopilot log rotates at approximately 4 MiB and retains three archives. Warn, Error, exception, forced, multiline, and long diagnostic entries are never duplicate-suppressed.

## Documentation

- `Docs/UserGuide.zh-CN.md` — detailed Chinese player guide.
- `Docs/Uninstall.zh-CN.md` — save-safe disable and removal procedure.
- `Config/README.zh-CN.md` — configuration and Local-data layout.
- `CHANGELOG.md` — release notes.

## Uninstall

Use `Notes / safety -> Prepare uninstall` before disabling or removing the mod. Test physical removal on a copied save first. Vanilla item, liquid, trade, repair, recharge, learned-recipe, and journal-note changes that already occurred are not automatically reversed.

## Feedback

When reporting a Beta issue, include the game build, enabled mods, the action performed, expected and actual behavior, and relevant Qud Autopilot log lines. Never test a new automation path for the first time on your only long-term save.
