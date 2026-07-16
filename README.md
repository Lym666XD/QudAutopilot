# Qud Autopilot

Local Caves of Qud automation and quality-of-life mod. Current version: `0.1.0`.

## Current status

- Current committed baseline: `main` / `f418e3c`; the working tree contains the pending split ammunition/power-cell ejection release-candidate changes.
- At 19:47 on 2026-07-14, the game compiled and loaded the then-current 63 production scripts, applied Harmony, recorded zero Qud Autopilot Warn/Error lines, and saved successfully. That session occurred before commit `1c0cc48` and also enabled QudTweaker, so it is not current single-Mod release proof.
- The current working tree exposes separate confirmed ammunition and power-cell ejection actions. Both hard-skip any target or contained payload holding liquid and conservatively skip the known empty-peer stack-merge edge. The retained Safe Stack/Unload harness passes 45/45 and all 63 production scripts compile warnings-as-errors against the 2026-07-16 local game DLL; gameplay behavior is not yet smoke-tested.
- Historical automated results remain static evidence, not a release verdict. The current working tree still requires a full restart, single-Mod compile/load and targeted gameplay smoke.

`implemented`, `smoke pass`, and `verified` are deliberately different states. See `Docs/Validation.zh-CN.md` for the current split, active matrices, and evidence.

## What it does

- Rule-driven autoget, Nearby/Zone Pickup, buying, and selling.
- Standard Scrap follows the vanilla automatic-disassembly switch and trigger chain. Other items require an exact runtime Blueprint selected from eligible direct-inventory objects.
- Trade helpers select candidates but never confirm the offer; optional empty-trade filtering and vendor repair/recharge are default-off.
- Reactive/manual reload and cell replacement. Equipment Maintenance offers separate, confirmed ammunition and power-cell ejection; neither action drains liquid, and liquid-bearing targets or payloads are always skipped.
- Tidy Pack consolidates 18 classified ordinary vanilla pure liquids and then delegates same-item stacking to vanilla. Its menu contains only `Auto tidy after rest`, `Run tidy pack`, and `Back`; zone changes do not trigger Tidy.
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

1. Compile and load one frozen release commit after a full game restart.
2. Smoke the cleaned menu, conservative fresh-install defaults, three-button Tidy, and Auto Charge cache behavior.
3. Complete the retained Autoget, trade, Autoexplore, disassembly, coexistence, and physical-uninstall matrices. Beta logging and optional `Player.log` mirroring remain enabled by default until Autoget and trade have finished gameplay validation.
4. Smoke the split ammunition/power-cell ejection actions, including non-empty liquid targets, empty same-Blueprint peers, original false/veto, final holders and modern-inventory refresh/drag behavior.
5. Build a clean Workshop staging folder, publish it privately, subscribe to that artifact, and smoke the subscribed copy before any public release.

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

The manifest loads only `Scripts` and `XML`, but Workshop upload still needs a clean staging directory. Publish only the manifest, runtime source/XML, packaged rule templates, selected player documentation, `preview.png`, and the generated `workshop.json`. Never upload `.git`, `Tools`, build products, active Local state, DLLs, or PDBs.
