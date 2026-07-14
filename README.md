# Qud Autopilot

Local Caves of Qud automation and quality-of-life mod. Current version: `0.1.0`.

## Current status

- Committed baseline: `main` / `b5c1cdf`.
- The disassembly simplification and 18-liquid policy passed 66-script warnings-as-errors compilation and **645/645** automated checks. They have not yet received a post-build gameplay matrix.
- The current uncommitted working tree adds a three-button, rest-only Tidy menu; Auto Charge rule/profile caches; and a read-only shortcut to the vanilla faction reputation screen.
- Those working-tree changes have not been compiled or loaded by the game. The 2026-07-14 logs came from an older DLL and are historical evidence only.

`implemented`, `smoke pass`, and `verified` are deliberately different states. See `Docs/Validation.zh-CN.md` for the current split, active matrices, and evidence.

## What it does

- Rule-driven autoget, Nearby/Zone Pickup, buying, and selling.
- Standard Scrap follows the vanilla automatic-disassembly switch and trigger chain. Other items require an exact runtime Blueprint selected from eligible direct-inventory objects.
- Trade helpers select candidates but never confirm the offer; optional empty-trade filtering and vendor repair/recharge are default-off.
- Reactive/manual reload, cell replacement, and rule-filtered ammo/cell unload.
- Tidy Pack consolidates 18 classified ordinary vanilla pure liquids and then delegates same-item stacking to vanilla. Its menu contains only `Auto tidy after rest`, `Run tidy pack`, and `Back`; zone changes do not trigger Tidy.
- A read-only shortcut opens the vanilla faction reputation page, including while the Qud Autopilot master switch is off.
- Local blueprint/XML information, importance markers, optional vanilla journal notes, Mass Psychometry confirmation, message filters, autoexplore assistance, and two-bump vanilla Auto-dig.

## Safety and save boundary

- Default modules do not add Qud Autopilot objects, parts, effects, abilities, systems, or blueprints to saves.
- Mutable JSON, logs, migration backups, and per-GameID indexes live under `DataManager.LocalPath("QudAutopilot")`.
- Object transactions perform eligibility checks, submit one vanilla action, observe the minimum final state, and stop on the first failure. They do not invent stronger rollback than vanilla provides.
- Unknown configuration, liquid, API shape, or Harmony target results in no automation rather than guessed execution.
- A loaded-scope footprint scan is diagnostic only; physical disable/remove/reinstall saves remain the release proof.

## Keybinds

Bind `QudAutopilot_OpenMenu`. `QudAutopilot_RunSell` is an optional Trade UI shortcut. Most actions are available from the main menu.

## Current gates

1. Compile and load the current working tree after a full game restart.
2. Smoke the three-button rest-only Tidy menu, faction shortcut, and Auto Charge cache behavior.
3. Reproduce the Unload edge involving a cell-bearing item that becomes invalid after vanilla removal/stacking; verify modern inventory drag/refresh behavior.
4. Complete the retained Autoexplore, disassembly, trade, inventory-transaction, coexistence, and physical-uninstall matrices.

## Later candidates

- A read-only `Explain this item` view showing the matching pickup/buy/sell/disassembly/unload rule and final skip reason.
- Further Auto Charge scan optimization only if fresh post-cache logs still show measurable cost.
- Single-line Tidy reports when a manual/rest run changes nothing.

Not planned: high-value-cell protection, automatic combat, ammo recovery, mixed-liquid merging, automatic trade confirmation, network Wiki dependency, default journal writes, or global faction/hostility changes. Appearance remains a separate QudTweaker concern.

## Documentation

- `Docs/UserGuide.zh-CN.md` — player-facing behavior and settings.
- `Docs/RulesAndPipelines.zh-CN.md` — current rules, safety boundaries, and transaction semantics.
- `Docs/Validation.zh-CN.md` — current state, roadmap, active matrices, and build/runtime evidence.
- `Docs/Uninstall.zh-CN.md` — save footprint and removal procedure.
- `Docs/UpstreamEnergyCellReplacementBugReport.md` — standalone upstream vanilla Replace Cell report.

Historical plans, audits, baselines, and Workshop surveys were merged into the files above; git history remains their archive.

## Repository hygiene

The manifest loads only `Scripts` and `XML`. Tools, documentation, build products, active Local state, DLLs, and PDBs are not publishable runtime assets.
