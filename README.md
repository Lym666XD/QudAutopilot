# Qud Autopilot

Local Caves of Qud automation and quality-of-life mod. Current version: `0.1.0`.

## Current status

`main` is the game-test branch. Commit `5192084` has completed a real 66-script load:

- only `Scripts` and `XML` entered the game loader;
- compilation and Harmony application succeeded;
- the new value-parameter autoget item-event hook executed in game;
- the session continued for about 21 minutes after that hook, saved successfully, and produced no old `CheckForAdjacent_Patch`, `GetTypeInfoCount`, `PlatformNotSupportedException`, `RunSegment`, `MODERROR`, or Qud Autopilot warning/error signature.

This verifies the loader and runtime hotfix smoke. It does **not** replace the still-open gameplay matrices for autoexplore, disassembly, trade, inventory transactions, other-mod coexistence, or physical uninstall.

## What it does

- Rule-driven autoget, Nearby/Zone Pickup, buying, and selling. Disassembly uses a deliberately smaller policy: the original `Automatically disassemble scrap` switch handles standard Scrap that passes hard protection, while other items also require an exact blueprint allowlist entry.
- Trade UI helpers select candidates but never confirm the offer; optional empty-trade filtering and modern TradeScreen vendor repair/recharge remain default-off.
- Reload, auto/manual cell replacement, and rule-filtered ammo/cell unload.
- Tidy Pack with manual Run plus one default-off zone/rest toggle. Liquid consolidation accepts only 18 classified ordinary vanilla pure liquids, delegates each transfer to one vanilla `MixWith`, and skips dangerous, special, mixed, unknown, mod-provided, and same-ID replacement liquids. Safe Stack is a separate vanilla `CheckStack` step.
- Local blueprint/XML panel with a default-off unidentified-item spoiler toggle.
- Importance markers, optional vanilla journal notes, and location notes.
- Mass Psychometry confirmation only when the player activates Psychometry from the vanilla ability list; an item's Psychometry action remains the original single-item action.
- Exact Watervine and blocked-path message filters, separate from external-log deduplication.
- Autoexplore preparation, stop reasons, and distant-hostile handling.
- Manual-bump Auto-dig: first bump uses vanilla `AutoEquip`; the next bump uses the complete vanilla Digging/Drill/Combat chain.

## Save and uninstall rule

Default modules must not add Qud Autopilot custom objects, parts, effects, abilities, game systems, or blueprints to saved games.

Preferred state:

- runtime Harmony/event patches;
- mutable JSON and logs under `DataManager.LocalPath("QudAutopilot")`;
- external per-save state keyed by the vanilla `GameID`;
- only explicit vanilla persistence, such as journal notes, learned recipes, equipment changes, or inventory transactions.

The loaded-scope footprint audit is diagnostic only. Physical-disable/remove/reinstall saves remain the release proof.

## Keybinds

Bind `QudAutopilot_OpenMenu`. `QudAutopilot_RunSell` is an optional Trade UI shortcut. Most actions are available from the main menu.

## Active test priorities

1. Autoexplore: ordinary, adjacent, `AutogetOnly/GetAdjacentAction`, zone transitions, vanilla/other-mod veto, and a 100-turn error-free run.
2. Disassembly: original auto-scrap toggle, standard Scrap, exact-blueprint allowlist, hard-protection, one-shot legacy exact-rule migration, energy/veto/stale-object behavior, and coexistence.
3. Trade: buy/sell selection, Zone Trade, price/reserve-water behavior, vendor services, UI refresh, stale objects, and Workshop coexistence.
4. Remaining inventory, Tidy, Wiki/Psychometry, marker/message, Auto-dig, and physical-uninstall matrices.

The loader/Harmony/Commands XML hotfix smoke is complete and is no longer an open gameplay task.

## Future work

- Remove the per-turn charge-rule materialization/log hot-path noise observed in the real session.
- Keep appearance customization in the separate QudTweaker roadmap.
- Keep the low-interruption/hostility-adjustment concept as a separate future mod, not a Qud Autopilot feature.

## Documentation

- `Docs/UserGuide.zh-CN.md` — player behavior and options.
- `Docs/RulesAndPipelines.zh-CN.md` — current rule and transaction semantics.
- `Docs/TestPlan.zh-CN.md` — active manual regression matrix.
- `Docs/Milestones.zh-CN.md` — current state and release gates.
- `Docs/DevelopmentGoals.zh-CN.md` — product direction.
- `Docs/FutureWork.zh-CN.md` — documented research directions, not implementation authorization.
- `Docs/ValidationResults.zh-CN.md` — the single evidence archive.
- `Docs/ValidationBaseline.zh-CN.md` — immutable audit starting point.
- `Docs/SafetyRefactorPlan.zh-CN.md` and `Docs/MaintainabilityAudit.zh-CN.md` — condensed historical decisions and rollback boundaries.
- `Docs/WorkshopModSurvey.zh-CN.md` — relevant Workshop comparison.
- `Docs/Uninstall.zh-CN.md` — save footprint and removal procedure.
- `Docs/UpstreamEnergyCellReplacementBugReport.md` — upstream vanilla Replace Cell partial-failure report.

## Repository hygiene

The manifest loads only `Scripts` and `XML`. `Tools`, documentation, build products, and harness source must never enter the game compiler.

Tracked release assets are source scripts, XML, immutable rule templates, the configuration-location pointer, and documentation. `Logs/`, active `Config/state/`, retired `combat.json`, `bin/`, `obj/`, `ModAssemblies/`, DLLs, and PDBs are not publishable runtime assets.
