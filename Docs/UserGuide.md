# Qud Autopilot Player Guide

Version: `0.1.0 Beta`

Updated: 2026-07-17

Qud Autopilot is a safety-first collection of opt-in automation and quality-of-life helpers. Its main interface is one in-game menu. Most behavior-changing automation is disabled on a fresh install; informational display helpers may be enabled by default.

## Quick start

1. Enable the mod and allow scripting mods when Caves of Qud asks.
2. Open Key Mapping and bind `QudAutopilot_OpenMenu`.
3. Open `Status / config` and choose `Initialize/check config`.
4. Review `Show automation settings`.
5. Enable only the actions you want, preview them, and then run them.
6. Keep the external log enabled while testing the Beta.

The optional `QudAutopilot_RunSell` command is a Trade-layer shortcut. Almost everything can be reached from the main menu.

## Global options

The normal game Options screen contains Qud Autopilot settings for:

- the master switch;
- safe automation;
- player messages;
- external and Unity logging;
- repeated-log reduction;
- optional watervine pass-by message filtering;
- optional blocked-path message deduplication;
- the current parasang status-bar marker;
- command tracing;
- safety scan range.

The master switch disables gameplay patches and automation. Status, configuration, cleanup, path reporting, and uninstall recovery remain available where needed.

`Prefer safe automation` stops supported automation near perceptible danger. It is not a substitute for player judgment.

## 1. Status / config

Menu order:

1. `Show status` reports the master switch, safety mode, logging, Auto-dig, autoexplore, and configuration state.
2. `Show automation settings` prints the validated external settings currently in use.
3. `Review/approve pending legacy migration` shows a migration proposal before any ambiguous older configuration is adopted.
4. `Initialize/check config` creates missing Local files from packaged templates and validates existing files.
5. `Select rule profile` chooses which rule profile is active.
6. `Create rule from item` builds a rule from a directly carried item.
7. `Show config/log paths` reports the exact Local paths used on this computer.

Mutable configuration is stored under `DataManager.LocalPath("QudAutopilot")`, outside both the Workshop installation and the save. Packaged files under `Config/rules/` are read-only defaults.

If a file is invalid or contains unknown state, the affected action pauses and preserves the original bytes for diagnosis. Other independent features can continue.

## 2. Pickup / zone loot

Menu order:

1. `Edit pickup whitelist` manages blueprint, bit, and tier criteria.
2. `Toggle vanilla autoget rule hook` lets validated Qud Autopilot rules participate in vanilla autoget decisions.
3. `Toggle pickup player-dropped items` controls whether your own dropped items may be selected.
4. `Toggle pickup liquid containers` controls whether containers holding liquid may be selected for pickup. This does not relax Tidy Pack or unload liquid safety.
5. `Set pickup overweight allowance` permits a configured amount above ordinary carrying capacity.
6. `Preview nearby pickup` shows the nearby plan without changing objects.
7. `Run nearby pickup` submits original pickup actions for eligible nearby objects.
8. `Preview zone pickup` shows the full-zone plan.
9. `Run zone pickup` submits original pickup actions for eligible zone objects.
10. `Browse/sort zone loot` opens a read-only sorted zone report.
11. `Create rule from item` creates a rule from an inventory item.

Pickup obeys hard checks for danger, ownership, important and quest items, equipment and holders, object context, configuration validity, and capacity. A JSON allow rule cannot bypass these checks.

## 3. Disassembly

Menu order:

1. `Original Automatically disassemble scrap` toggles the original game option.
2. `Manage/remove exact blueprint allowlist` reviews and removes allowed runtime blueprints.
3. `Add exact blueprint from inventory item` shows eligible directly carried items. Blueprints already on the allowlist are omitted.
4. `Preview eligible carried items` shows the exact planned set.
5. `Run eligible carried items now` submits the original disassembly action chain.

Standard Scrap and the live vanilla `Treat as Scrap` toggle need no Qud Autopilot rule. Every other item requires an exact runtime blueprint on the allowlist. `Treat as Scrap` is queried from the game each time and is never copied into the Qud Autopilot list. Saved blueprint entries are sorted case-insensitively in descending order so the JSON remains easy to inspect.

Disassembly never automates important, quest, special, owned, unidentified, equipped, filled, player-crafted, or confirmation-required items. These safety checks still apply to items matched by vanilla `Treat as Scrap`.

## 4. Trade / buy / sell

Menu order:

1. `Manage/remove exact buy blueprint list` reviews and removes permanent buy entries.
2. `Manage/remove exact sell blueprint list` reviews and removes permanent sell entries.
3. `Add exact sell blueprint from inventory item` shows eligible directly carried items. Blueprints already on the list are omitted.
4. `Browse zone trade` reports available trade targets in the zone.
5. `Structured preview browser` opens the shared read-only browser.
6. `Hide trade option when final trader has no entries` hides only a confirmed empty final-trader conversation option.
7. `Bulk vendor Repair all / Recharge all` adds optional buttons to the modern Trade UI.
8. `Confirm bulk vendor estimated total` controls the price confirmation before bulk services.

The modern Trade UI also has a `Trade Lists` action. It can add an exact buy blueprint by selecting one of the current merchant's eligible items, add an exact sell blueprint from direct inventory, or manage either list. Blueprints already on the corresponding list are omitted. Buy and sell lists accept exact runtime blueprints only; legacy name, part, bit, tier, fuzzy, and advanced JSON trade rules are ignored.

Bind the Trade-layer command `QudAutopilot_RunSell` to one key. Its legacy command ID is preserved for existing bindings. One press marks full stacks on both sides:

- Merchant side: exact buy-blueprint matches.
- Player side: exact sell-blueprint matches plus items currently enabled through vanilla `Treat as Scrap`.

Vanilla `Treat as Scrap` is read live and is never copied into the permanent sell list. Built-in standard Scrap is not automatically sold unless the player explicitly marks its type with `Treat as Scrap`.

The command does not calculate water, reserve funds, or carry allowance. It never clears manual selections, rebuilds the Trade list, or presses the final `Offer` button. The original Trade UI continues to display totals and enforce the final transaction. Important, quest, special, unique, unidentified, equipped, implanted, trade-protected, and liquid-filled sell items are rejected by hard checks.

Bulk repair and recharge use original game pricing and commit one item at a time. A later failure does not invent a rollback for earlier completed vanilla changes.

## 5. Equipment maintenance

Menu order:

1. `Auto reload empty weapons` enables reactive reloading.
2. `Run reload once` performs one confirmed maintenance pass.
3. `Auto charge maintenance` enables charge upkeep.
4. `Set low charge threshold` sets the percentage at or below which replacement is considered.
5. `Set minimum replacement gain` prevents replacements that provide too little improvement.
6. `Run charge maintenance once` performs one pass.
7. `Reactive cell replacement` responds when equipment needs a cell.
8. `Run empty/missing cell replacement once` performs one replacement pass.
9. `Eject ammunition...` previews and separately confirms ammunition ejection.
10. `Eject power cells...` previews and separately confirms power-cell ejection.
11. `Prompt for mass Psychometry on ability activation` offers a batch confirmation when the Psychometry ability is activated.

### Ammunition and power-cell ejection

The two ejection actions are intentionally separate. Each requires its own preview and confirmation.

They never empty, pour, drain, or transfer liquid inside an item. If the target item or the contained ammunition or cell holds any liquid, the entire candidate is skipped. This includes neutron flux, mixed liquids, unknown liquids, and liquids added or replaced by another mod.

This rule cannot be relaxed by `unload.json` or another external rule.

### Mass Psychometry

Mass Psychometry requires the original prerequisites, including Tinkering and the Psychometry ability. It considers only identified, directly carried artifacts that are currently learnable. The normal Psychometry action on one item remains the original single-item operation.

## 6. Tidy Pack

Menu order:

1. `Auto tidy after rest` schedules a tidy pass after a completed rest session.
2. `Run tidy pack` runs it manually.

Tidy Pack consolidates only 18 classified ordinary vanilla pure liquids. It never mixes liquid IDs. Dangerous, rare or special, mixed, unknown, mod-provided, and same-ID replacement liquids are rejected before planning.

Compatible loose liquid cells can be transfer targets only. Socketed cells are never changed. After liquid consolidation, full Tidy Pack delegates ordinary same-item restacking to vanilla Safe Stack.

Auto tidy observes rest completion only. A zone change does not itself schedule a tidy pass.

## 7. Information / wiki

Menu order:

1. `Local wiki/XML access and item action` enables read-only local blueprint information.
2. `Allow full wiki/XML for unidentified items` is an explicit spoiler option.
3. `Unread book marker` marks books not yet read.
4. `Unlearned data disk marker` marks disks whose recipe is not yet known.
5. `Low cell marker` marks low-charge cells.
6. `Important NPC marker` adds runtime importance hints such as quest-giver or restock signals.
7. `Cooking ingredient hints` adds read-only ingredient information.
8. `Show current parasang region in status bar` appends `NW`, `N`, `NE`, `W`, `C`, `E`, `SW`, `S`, or `SE` to the modern status bar.
9. `Blueprint / local XML panel` opens the local information panel.
10. `Structured preview browser` opens a shared read-only browser.
11. `Manage important target notes` manages optional vanilla journal notes.

The parasang marker is display-only. It is hidden on the world map and while the player is lost. It patches only the modern status-bar field; it does not change `Zone.DisplayName`, saved zone names, quest text, or journal text.

Display markers do not rename objects or add custom parts. They disappear when the mod is disabled.

## 8. Explore

Menu order:

1. `Auto digging` enables conservative digging assistance.
2. `Prepare before autoexplore` enables an optional preflight.
3. `Autoexplore prep reloads` allows the preflight to reload.
4. `Autoexplore prep picks up allowlist` allows the preflight to collect eligible nearby items.
5. `Autoexplore prep inventory hint` shows an inventory advisory hint.
6. `Ignore distant non-targeting hostiles` permits autoexplore to ignore hostiles beyond the configured range only when they are not targeting the player.
7. `Set hostile ignore range` sets that distance.
8. `Show autoexplore stop reasons` explains supported stop conditions.

Auto-dig equips an appropriate original-game digging tool when one is available, stops the triggering movement, and requires another bump. It does not automatically tunnel through an unknown route in one uninterrupted action.

The distant-hostile option does not ignore nearby enemies or enemies targeting the player. Other danger and autoexplore checks remain in force.

## 9. Notes / safety

Menu order:

1. `Safety report` shows current readiness, configuration, and risk information.
2. `Manage important target notes` manages optional important-target journal notes.
3. `Manage current-location note` manages one optional current-location journal note. Its note text can include the parasang region independently of the status-bar option.
4. `Prepare uninstall` performs loaded-scope cleanup and a save-footprint audit.

Journal notes are ordinary vanilla map notes. Turn off their automatic setting before clearing them, or the next supported update may recreate them.

Run `Prepare uninstall` before disabling or removing the mod, then follow `Uninstall.md` using a copied save.

## Safety boundaries

- Unknown or invalid configuration fails closed.
- External rules cannot bypass hard liquid, quest-item, importance, identification, ownership, equipment, holder, or action-context checks.
- Object-changing operations use original game actions and stop at the first uncertain failure.
- Earlier completed vanilla changes are not rewritten with a custom rollback.
- The mod does not add save-required custom objects, parts, effects, abilities, game systems, or blueprints.
- Automatic combat, automatic Offer confirmation, ammo recovery, mixed-liquid merging, high-value-cell policy, and global faction or hostility changes are outside the 0.1.0 scope.

## Logging and bug reports

The main log is stored under `Local/QudAutopilot/logs/QudAutopilot.log`. Use `Status / config -> Show config/log paths` to display its absolute location.

The log rotates at approximately 4 MiB and keeps three archives. Warnings, errors, exceptions, forced entries, multiline reports, and long diagnostics are not removed by repeated-log suppression.

When reporting a bug, include:

- the Caves of Qud version or Steam build;
- the enabled-mod list;
- whether the save was created before installing Qud Autopilot;
- the exact menu action or command;
- expected and actual behavior;
- relevant Qud Autopilot and Player.log lines.

Some Beta features have not yet been fully tested. They are designed not to corrupt saves or make saves depend on the mod, but completed vanilla changes remain real. Back up important saves and test new automation paths on a copy. Bug reports and feedback are welcome.
