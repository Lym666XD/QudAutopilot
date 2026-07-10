# Qud Autopilot

Qud Autopilot is a local Caves of Qud automation and quality-of-life mod.

Current version: `0.1.0`.

## Current Scope

- Adds a local mod manifest.
- Exposes only two keybind commands under `Mod: Qud Autopilot`: the main menu and the Trade UI vendor-junk selector.
- Collapses repeated short Info/Debug log lines into summaries while preserving warnings, errors, exceptions, and reports.
- Adds a single Qud Autopilot menu command that can run the current preview/run helpers without requiring separate keybinds.
- Adds a shared runtime item-rule/facts layer for autoget, disassemble, sell, unload, and related modules, including fuzzy text matching.
- Adds manual disassembly preview/run commands driven by external JSON rules.
- Adds optional safe auto-disassembly after Qud Autopilot pickup completes.
- Adds manual nearby pickup preview/run commands driven by external JSON rules.
- Hooks vanilla autoget so enabled `autoget.json` pickup rules can affect `ShouldAutoget` / `CanAutoget`.
- Adds configurable copper-wire autoget behavior for Argyve's quest or always-on pickup.
- Adds an in-game rule editor that writes pickup allow/deny, disassemble, and sell rules to external JSON.
- Adds zone pickup preview/run commands that start a runtime-only AutoAct action for reachable matching items.
- Adds a zone loot browser that sorts matching candidates by distance, value, value/weight, weight, tinker bits, or name before starting runtime-only pickup.
- Adds protected storage tracking in external JSON so pickup/autoget skip player storage cells without writing custom state to the storage objects.
- Adds manual reload run commands using the vanilla reload event.
- Adds optional reactive reload when firing an empty missile weapon.
- Adds charge/replacement run commands for EnergyCellSocket devices using external charge rules, plus optional automatic empty/low cell maintenance.
- Adds unload-all run commands for ammo and energy cells, with rule filtering and an equipped-container whitelist.
- Adds vendor-junk preview commands driven by external sell rules. In the trade UI, it can select matching player-side entries without confirming the trade.
- Adds a safe zone trade browser that aggregates current-zone merchant inventories, excludes companions/slaves/player-owned creatures/non-merchants, and hands off to the original Trade UI for the chosen seller without virtual items.
- Adds a read-only structured preview browser for inventory/equipment, disassembly candidates, vendor-junk candidates, and inventory-advisor lists, with text filtering, sorting, and selected-entry inspection.
- Adds a Tidy Pack action that consolidates liquids, then runs conservative same-item restacking for non-container, non-artifact, non-liquid item stacks.
- Normalizes vanilla scrap toggle keys for robot limbs and modded items, optionally.
- Adds liquid consolidation preview/run commands for pure liquids and liquid-fueled cells.
- Adds a local blueprint/XML panel for inspecting runtime parts, blueprint lineage, tags/properties, stats, XML excerpts, ammo, cells, liquids, and enhanced weapon/ammo/charge/use details.
- Adds a local XML/Wiki item action that opens the blueprint/XML panel for the selected object without opening a network wiki.
- Adds campfire cooking ingredient hints by appending prepared ingredient/liquid meal effects in the picker through a runtime UI patch.
- Adds a Sundries-style mass psychometry prompt when the player actively uses Psychometry, learning vanilla tinker recipes from identified artifacts without adding custom saved parts.
- Adds a read-only debug dump for the player, current cell, inventory/equipment, trade screen entries, and blueprint summaries.
- Adds an in-game test matrix helper that reports current location, inventory/zone materials, feature switches, safety, footprint audit status, suggested next manual validation actions, a final validation wizard, optional manual pass/fail records in external JSON, validation markdown export, and confirmed non-deferred milestone checklist backfill from latest pass evidence.
- Adds runtime importance markers for unread books, unlearned data disks, low-charge cells, legendary/water-ritual NPCs, merchants, quest objects, trainer-tagged NPCs, and restocking merchants without adding custom saved parts.
- Adds optional important-target journal notes for visible legendary/water-ritual NPCs and merchants. This is off by default and can be cleaned from the in-game important-target menu.
- Adds optional current-location journal notes with parasang 3x3 region markers. This is off by default and can be cleaned from the in-game location-note menu.
- Shows parasang 3x3 region markers in zone loot reports without writing custom zone state.
- Adds an Autoexplore+ style runtime event patch so distant non-targeting extra-sensory hostiles do not interrupt autoexplore, with throttled stop-reason messages for hostiles that are not ignored.
- Adds a pre-autoexplore preparation hook for safe reload, nearby pickup allowlist, and lightweight inventory hints.
- Keeps carried Drill-part tool detection for future auto-digging, but disables the unsafe temporary Digging/auto-pathing implementation.
- Moves feature-level switches into the Qud Autopilot menu and external `automation_settings.json`; game Options only keep the global enable/safety/logging controls and safety scan range.
- Routes the main menu and Trade UI command through Harmony command patches instead of installing a persistent player part.
- Keeps a legacy cleanup part only to remove an earlier development listener if it exists in a test save.
- Writes development logs to `Logs/QudAutopilot.log`.
- Adds path and uninstall-preparation reports for debugging and safe removal.
- Adds a Chinese test behavior plan at `Docs/TestPlan.zh-CN.md`.
- Adds external rule profiles (`default`, `minimal-safe`, `tinker`, `rifle-looter`, `merchant-run`) with an in-game selector.
- Creates external config files under `Config/rules` and `Config/state`.

## Design Constraint

Default modules should not add custom objects, parts, effects, game systems, or object blueprints to saved game state. Prefer Harmony patches, runtime-only caches, and external JSON settings.

## Next Modules

- Smart autoget profile and blacklist.
- Profile templates and richer in-game configuration editing.
- Modern Look UI polish and unified configuration editing.
- Autoexplore and auto-digging in-game verification.
- One-step combat helpers are deferred until in-game testing feedback.
