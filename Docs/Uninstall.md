# Disabling and removing Qud Autopilot

Updated: 2026-07-17

Qud Autopilot is designed not to make saves depend on custom objects, parts, effects, abilities, game systems, or blueprints. Runtime patches and external JSON stop applying when the mod is disabled. Vanilla changes that already happened are not automatically rolled back.

## Before disabling the mod

While outside combat and AutoAct, open `Notes / safety -> Prepare uninstall`, read the confirmation, and choose Yes. This is the supported 0.1.0 cleanup and footprint-audit entry.

It will:

- detect a Qud Autopilot appearance baseline for the current save and ask whether to restore it or keep the current appearance;
- remove legacy Local Wiki bookkeeping properties from the loaded scope;
- scan the player, inventory, equipment, current zone, and loaded systems;
- report suspicious names or properties containing `QudAutopilot`;
- write the full result to `Local/QudAutopilot/logs/QudAutopilot.log`.

`No QudAutopilot save-state footprint found` means only that the scanned loaded scope was clean. Unloaded zones are outside that proof.

## Recommended procedure

1. Copy the target save.
2. Turn off both automatic journal-note settings.
3. Clear the important-target and current-location notes created by Qud Autopilot.
4. Run `Prepare uninstall`.
5. Save again so loaded-scope cleanup is written into the save.
6. Exit the game completely.
7. Disable Qud Autopilot on the copied save, then load, move, change zone, save, and reload.
8. Exit completely, physically remove the mod, and repeat those checks, including revisiting older zones.
9. If needed, reinstall the mod and test the same copied save again.

Do not perform the first physical-removal test on your only long-term save.

## What may remain after removal

| Feature | State after removal |
|---|---|
| Autoget, pickup, Trade UI, message filters | Runtime behavior disappears; no custom save-required type remains. |
| Charge, unload, repair, recharge, disassembly | Completed vanilla item, cell, ammunition, water, repair, recharge, and bit changes remain. |
| Tidy Pack and Safe Stack | Completed vanilla liquid composition, container volume, and stack changes remain; pending reports are not saved. |
| Wiki and structured preview | Read-only; legacy bookkeeping can be cleaned from the loaded scope by `Prepare uninstall`. |
| Psychometry | Vanilla learned blueprints and known recipes remain. |
| Display markers and parasang status marker | Display-only; they disappear when the mod is disabled. |
| Appearance editor | The chosen base-game tile and vanilla Render colors remain readable. `Prepare uninstall` can restore the retained first baseline, or you may deliberately keep the current appearance. |
| Journal notes | Vanilla map notes remain until explicitly removed by the relevant cleanup action. |
| Tidy scheduler | Rest-session and pending state exist only in the current process and disappear on exit. |
| Auto-dig | Vanilla equipment relationships and the tool's original Digging behavior may remain; no Qud Autopilot token or part is added. |
| External logs and cache | Not stored in the save. Local files can be kept or removed separately. |

Partial original-game or other-mod transactions may also remain. The uninstall helper does not try to reverse them.

## Cleaning journal notes

### Important targets

1. Open `Manage important target notes`.
2. Turn `Automatic journal notes` OFF.
3. Choose `Clear Qud Autopilot important-target journal notes`.

### Current location

1. Open `Manage current-location note`.
2. Turn `Automatic current-location note` OFF.
3. Choose `Clear Qud Autopilot current-location journal notes`.

Turn off each automatic setting before clearing its notes. Otherwise the next player turn or zone change may recreate them. If the external note index is invalid, the original bytes are preserved and cleanup can still remove notes from the current save by their stable prefix.

## External files

The following directories are outside game saves:

- `Local/QudAutopilot/rules/`
- `Local/QudAutopilot/state/`
- `Local/QudAutopilot/logs/`
- `Local/QudAutopilot/backups/`
- `Local/QudAutopilot/migration/`

Removing the Workshop mod directory does not remove Local data. After completing the disable, physical-removal, and reinstall test matrix, you may delete `Local/QudAutopilot` if you no longer need it. Doing so does not remove a type required by a save, but it permanently removes your rules, logs, migration backups, note indexes, appearance baselines, and other external recovery data. Restore an appearance before deleting Local data if you may want the recorded first appearance again.

## Older-save caution

Keep disposable copies of three save types when testing removal:

1. a save using default settings;
2. a save that enabled both vanilla journal-note features;
3. a save that may contain a legacy `QudAutopilot_CommandListener`, legacy Local Wiki property, or legacy Digging footprint.

The compatibility shell attempts to remove an old development listener after loading. `Prepare uninstall` can clean only the loaded scope. Do not edit a save manually to remove a part or ability.

If the audit reports a footprint:

1. keep the save copy and logs;
2. inspect the complete `Prepare uninstall` audit in the log;
3. load the relevant zone while the mod is still present and save;
4. run `Prepare uninstall` again;
5. judge success only after a physical-removal load, action, save, and reload test.

For the first complete uninstall test, use only a copied save and retain the game build, enabled-mod list, and Qud Autopilot log.
