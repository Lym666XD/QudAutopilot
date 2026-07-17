# Changelog

## 0.1.0 Beta - 2026-07-17

- Added one consolidated Qud Autopilot menu with opt-in automation settings.
- Added rule-driven autoget, Nearby/Zone Pickup, buy, sell, and conservative trade helpers.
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
- Added a display-only current parasang marker to the modern status bar. It hides while the player is lost and does not alter stored zone, quest, or journal text.
- Rewrote the Workshop description and all published player documentation in English and aligned the feature list with the in-game menu order.
- Fresh-install behavior automation is disabled by default. Beta diagnostic logging remains enabled by default.

This Beta intentionally does not include automatic trade confirmation, automatic combat, ammo recovery, mixed-liquid merging, high-value-cell policy, or global faction/hostility changes.
