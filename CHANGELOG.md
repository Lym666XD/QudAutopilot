# Changelog

## Unreleased

- Fixed the Trade UI **Trade Lists** action freezing the game and filling the buy list with every item the merchant sold: the editor now runs on the game thread.
- Trade auto-mark now plans on the game thread and only writes the selections and repaints the open Trade screen on the UI thread; it refuses to apply if the screen or trader changed in between.
- The original game's automatic disassembly is now only widened by the exact-blueprint allowlist and never replaced; with an empty allowlist it behaves exactly as without the mod.
- Automation settings are re-verified on disk at most twice per second instead of on every option read, removing hundreds of filesystem calls per step during autoexplore and pickup.
- Added an off-by-default game option to hide the lines your own followers recite unprompted, such as some Pets of Harvest Dawn companions' remarks.
- Added an off-by-default Explore setting that stops autoexplore while one of your own Either/Or pets (Pets of Harvest Dawn DLC) is about to burst.
- Compiles and loads on the Diaspora expansion's `diaspora` Steam branch (game build 2.0.213) as well as on the main branch. On that branch the reactive-reload no-ammo prompt hook and the duplicate blocked-path message filter do not find their vanilla anchors and stay off; the game's own behavior is kept.

## 0.1.0 Beta - 2026-07-17

- Added one consolidated Qud Autopilot menu with opt-in automation settings.
- Added rule-driven autoget and Nearby/Zone Pickup plus conservative exact-blueprint trade helpers.
- Added reload, charge maintenance, reactive cell replacement, vendor repair, and vendor recharge helpers.
- Added separate confirmed ammunition and power-cell ejection actions.
- Added a non-overridable liquid boundary: ejection skips any target or payload holding liquid, including neutron flux and modded liquids.
- Added Tidy Pack for classified ordinary vanilla liquids and vanilla Safe Stack delegation.
- Added local item information, importance markers, journal helpers, Mass Psychometry confirmation, message filters, autoexplore preparation, and conservative Auto-dig assistance.
- Added strict external configuration validation, per-save Local data separation, migration backups, diagnostics, and a guided uninstall audit.
- Fixed Windows CRLF checkouts being misclassified as modified legacy rule templates, which could withhold all fresh Local defaults and block Tidy Pack.
- Fixed bulk power-cell ejection hiding loaded artifacts whenever an empty artifact with the same Blueprint existed; the original game's optional stack check applies to the ejected cell, not its container.
- Limited ammunition/power-cell preview skip details to objects that actually contain the selected payload type.
- Exact-disassembly inventory choices now omit blueprints already present in the allowlist, and saved blueprint entries are kept in case-insensitive descending order for readable JSON.
- Replaced duplicated buy and sell execution with one Trade-layer command that marks exact buy matches on the merchant side and exact sell matches plus live vanilla `Treat as Scrap` on the player side.
- Removed automatic-trade water, reserve, carry-weight, tier, bit, fuzzy, and advanced JSON planning. The original Trade UI remains responsible for totals and final confirmation.
- Stopped rebuilding the modern Trade list during automatic selection; existing row models and totals are updated in place to avoid the Unity UI crash path.
- Added item-only exact trade-list editors. Current-list entries are hidden from pickers, and saved buy/sell blueprints are sorted case-insensitively in descending order.
- Restored live vanilla `Treat as Scrap` participation in automatic disassembly without copying the toggle into Qud Autopilot's permanent allowlist.
- Added a display-only current parasang marker to the modern status bar. It hides while the player is lost and does not alter stored zone, quest, or journal text.
- Added a menu-driven, base-game-only character appearance editor with pending previews, strict original-body and asset validation, atomic external first-appearance baselines, exact five-field Render restoration, and uninstall restore-or-keep handling.
- Rewrote the Workshop description and all published player documentation in English and aligned the feature list with the in-game menu order.
- Added an MIT license for the original source code and documentation, with development and audit assistance credited in the README.
- Applied the base game's bright-magenta color to the Qud Autopilot prefix in popup titles without overriding item names or semantic status colors.
- Fresh-install behavior automation is disabled by default. Beta diagnostic logging remains enabled by default.

This Beta intentionally does not include automatic trade confirmation, automatic combat, ammo recovery, mixed-liquid merging, high-value-cell policy, or global faction/hostility changes.
