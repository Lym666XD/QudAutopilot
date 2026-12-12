# Qud Autopilot

Safety-first, opt-in automation and quality-of-life tools for Caves of Qud.

Version: `0.1.0 Beta`

## Beta notice

This is an early public test build. Some features have not yet been fully tested. Qud Autopilot is designed not to damage saves or make saves depend on the mod, but completed vanilla actions remain permanent. Back up important saves before first use and report unexpected behavior with the relevant log lines.

The mod does not add save-required custom objects, parts, effects, abilities, game systems, or blueprints. Runtime helpers fail closed when configuration, object state, ownership, or action context is uncertain.

## Setup

1. Subscribe or copy the mod into the Caves of Qud Mods directory.
2. Allow scripting mods when Caves of Qud asks.
3. Bind `QudAutopilot_OpenMenu` in Key Mapping.
4. Open **Status / config** and enable only the features you want.
5. Keep Beta logging enabled when reproducing a problem.

`QudAutopilot_RunSell` is the preserved ID of the optional Trade-layer shortcut. Despite the legacy name, one press now marks both merchant-side purchases and player-side sales; it never confirms the final **Offer**.

## Menu reference

### 1. Status / config

- Show the current feature status and all automation settings.
- Review and approve a pending legacy-configuration migration.
- Initialize or validate the external configuration files.
- Select a rule profile or create a rule from an inventory item.
- Show the configuration and log paths.

Configuration is stored outside the save and outside the Workshop installation. Invalid configuration pauses only the affected feature and preserves the original file for diagnosis.

### 2. Pickup / zone loot

- Edit the pickup whitelist and optionally hook the vanilla autoget rule check.
- Choose whether player-dropped items or liquid containers may be picked up.
- Set the permitted overweight allowance.
- Preview or run Nearby Pickup and Zone Pickup.
- Browse and sort zone loot or create a rule from an inventory item.

Pickup still checks ownership, importance, containers, liquids, carry limits, and live action context. External JSON cannot bypass those hard safety checks.

### 3. Disassembly

- Toggle the original **Automatically disassemble scrap** option.
- Manage or remove exact-blueprint allowlist entries.
- Add a blueprint from direct inventory; blueprints already on the list are hidden.
- Preview or run eligible carried items.

Standard Scrap and the live vanilla **Treat as Scrap** state need no Qud Autopilot rule. Treat as Scrap is read at action time and is never copied into the permanent list. Important, quest, special, owned, unidentified, equipped, filled, crafted, or confirmation-required items are protected.

Vanilla's own automatic disassembly is only ever widened, never replaced: an item on the exact-blueprint allowlist that passes every protection above is added to what vanilla already considers scrap. With an empty allowlist, vanilla automatic disassembly behaves exactly as it does without the mod.

### 4. Trade / buy / sell

- Manage exact buy and sell blueprint lists created from eligible items.
- In the modern Trade UI, use **Trade Lists** to select a buy blueprint from the current merchant or a sell blueprint from direct inventory. Existing entries are hidden.
- Press the bound `QudAutopilot_RunSell` Trade command once to mark exact buy matches on the merchant side and exact sell matches plus live **Treat as Scrap** matches on the player side.
- Browse zone trade and structured previews.
- Optionally hide an empty trade conversation entry.
- Optionally add **Repair all** and **Recharge all** to the modern Trade UI and confirm their estimated total.

Auto-marking preserves manual selections, ignores water-reserve and carry-planning calculations, and never presses **Offer**. Special, unique, quest, important, unidentified, equipped, implanted, trade-protected, or liquid-filled sell items remain protected. Built-in standard Scrap is sold only when its type is explicitly marked by the player.

### 5. Equipment maintenance

- Toggle automatic reloading or run reload once.
- Toggle charge maintenance, set the low-charge threshold and minimum replacement gain, or run it once.
- Toggle reactive cell replacement or replace missing and empty cells once.
- Use separate preview-and-confirm actions for **Eject ammunition...** and **Eject power cells...**.
- Optionally prompt for Mass Psychometry when the ability is activated.

Ejection never empties, pours, drains, or transfers liquid. Every target or payload containing liquid is skipped, including neutron flux and mod-provided liquids. Mass Psychometry accepts only identified, directly carried, currently learnable artifacts and still uses the original game learning path.

### 6. Tidy Pack

- Toggle automatic tidying after rest.
- Run Tidy Pack manually.

Tidy Pack consolidates only 18 classified ordinary vanilla pure liquids without mixing liquid IDs, then delegates ordinary item restacking to vanilla Safe Stack. Dangerous, rare, special, mixed, unknown, replaced, and mod-provided liquids are ignored. Compatible loose liquid cells may be destinations; socketed cells are never changed.

### 7. Information / wiki

- Toggle local wiki/XML access and its item action.
- Choose whether unidentified items may reveal full local XML information.
- Toggle unread-book, unlearned-data-disk, low-cell, and important-NPC markers.
- Toggle cooking ingredient hints.
- Show the current parasang region as NW, N, NE, W, C, E, SW, S, or SE in the modern status bar. It is hidden while lost.
- Open the blueprint/local XML panel or structured preview browser.
- Manage important-target notes.

The game Options screen can also hide the lines your own followers recite unprompted, such as some Pets of Harvest Dawn companions' remarks.

These tools are read-only unless an explicit note-management action is chosen. Display markers do not rename objects or add custom parts.

### 8. Appearance editor

- Choose from validated base-game Caste/Calling, original pregen, and proven humanoid appearance catalogs.
- Search by appearance name, group, ID, or base XML source.
- Select foreground and detail colors from fixed base-game solid colors.
- Preview the pending icon before confirming **Apply**.
- Reset to the current Caste/Calling or restore the first appearance recorded by Qud Autopilot for the current save.

The editor works only on the original player body with a stable save identity. Before the first change, it records an immutable external baseline. Only validated base-game tiles and vanilla Render fields are written; unknown, missing, or mod-provided resources fail closed. Pregen presets may apply their original background, while other choices preserve the current background.

### 9. Explore

- Toggle conservative Auto-dig assistance: it equips a suitable tool, then requires another bump.
- Prepare before autoexplore and choose whether preparation reloads, runs allowlisted pickup, or shows an inventory hint.
- Optionally ignore distant hostiles that are not targeting the player and set the distance threshold.
- Show autoexplore stop reasons.
- Optionally stop autoexplore while one of your own Either/Or pets (Pets of Harvest Dawn DLC) is about to burst.

These helpers do not add automatic combat or globally alter factions or hostility.

### 10. Notes / safety

- Show the current safety report.
- Manage important-target journal notes.
- Manage the current-location journal note, including its parasang-region indicator.
- Run **Prepare uninstall** before disabling or removing the mod.

If an appearance baseline exists, Prepare uninstall asks whether to restore it or retain the current vanilla appearance. Other completed vanilla gameplay changes are not automatically reversed.

## Configuration and logs

Packaged JSON files under `Config/rules/` are read-only templates. Mutable rules, automation settings, appearance baselines, logs, migration backups, and per-save indexes are stored under Caves of Qud's Local data directory.

Strict JSON validation rejects unknown or unsafe state instead of silently guessing. The external log rotates at approximately 4 MiB and retains three archives; warning, error, exception, forced, multiline, and long diagnostic entries are not duplicate-suppressed.

See:

- `Docs/UserGuide.md` for the detailed player guide.
- `Docs/Uninstall.md` for save-safe disable and removal steps.
- `Config/README.md` for configuration and Local-data layout.
- `CHANGELOG.md` for release notes.

## Compatibility and testing

The source compiles, and its Harmony patches apply, against the Caves of Qud Steam builds installed on 2026-12-12: the main branch (Steam build ID `27244811`, game build 2.0.211) and the Diaspora expansion's `diaspora` branch (Steam build ID `27337507`, game build 2.0.213), each with the Pets of Harvest Dawn DLC loaded. On the `diaspora` branch the reactive-reload no-ammo prompt hook and the duplicate blocked-path message filter stay off because the game's code changed. The subscribed Workshop artifact still needs broader gameplay and mod-compatibility testing.

Automatic Trade confirmation, automatic combat, ammo recovery, mixed-liquid merging, and global faction or hostility changes are intentionally not included.

## License and credits

Qud Autopilot's original source code and documentation are licensed under the [MIT License](LICENSE). `preview.png` is promotional artwork and is not included in the MIT license grant. Caves of Qud, its names, game assets, and third-party components remain the property of their respective owners and retain their own licenses.

Qud Autopilot is an unofficial project and is not affiliated with or endorsed by Freehold Games.

Development and audit assistance: OpenAI Codex.

## Feedback

Include the game build, enabled mods, action performed, expected and actual behavior, and relevant Qud Autopilot log lines. Never test a new automation path for the first time on your only long-term save. Bug reports and feedback are very welcome.
