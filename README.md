# Qud Autopilot

Local Caves of Qud automation and quality-of-life mod.

Current version: `0.1.0`.

## What It Does

Qud Autopilot consolidates common QoL automation into one menu:

- Rule-driven pickup, zone loot, disassembly, buying, and selling.
- Pickup/autoget safety hardening is implemented: vanilla capability vetoes stay authoritative and Nearby/Zone Pickup runs one original action per scheduler step. Gameplay topology/energy regression is still pending.
- Trade UI helpers that select candidates but never confirm the trade, plus an optional empty-trade-conversation filter.
- Optional modern-TradeScreen `Repair all` / `Recharge all`: preview first, then follow the same vanilla eligibility, payment, event, charge, and stack chains sequentially. Hidden inventory, natural body objects, implanted cybernetics, and rare liquids are outside its scope.
- Equipment maintenance: reload, one vanilla cell-replacement action per trigger, and rule-filtered ammo/cell unload.
- Tidy Pack: six common pure liquids only, using one vanilla `MixWith` per transfer plus conservative vanilla `CheckStack` restacking. Unsupported liquids are ignored.
- Local blueprint/XML item panel and local item action, no network wiki.
- Importance markers for unread books, unlearned data disks, low cells, merchants, legendary/ritual NPCs, quest/trainer/restock signals.
- Optional journal notes for important targets and current location.
- Batch Psychometry prompt and cooking ingredient hints.
- Autoexplore QoL: distant non-targeting hostile handling, stop reasons, and pre-explore preparation.
- Auto-digging is currently safe-paused; only carried drill-tool detection remains active.

Batch 4 inventory/liquid paths compile cleanly and pass 40/40 static/IL assertions; in-game veto, event, energy, partial-failure, and fault-injection matrices are still pending.

Batch 4A trade-entry and bulk-vendor-service paths compile cleanly and pass 38/38 static/reflection assertions. Their disposable-save, other-mod coexistence, price, partial-completion, input, and UI-refresh matrices still require in-game verification.

## Design Rule

Default modules should not add Qud Autopilot custom objects, parts, effects, game systems, or object blueprints to saved game state.

Preferred state:

- Runtime Harmony/event patches.
- Mutable JSON under `DataManager.LocalPath("QudAutopilot")`, outside the mod install directory.
- Per-save external state isolated under the vanilla `GameID`; logs, validation history, migration reports, and backups stay in the same Local root.
- Vanilla-only state changes only when explicit, such as journal notes or learned recipes.

## Keybinds

Bind this:

- `QudAutopilot_OpenMenu`

Optional Trade UI helper:

- `QudAutopilot_RunSell`

Most other actions are available from the Qud Autopilot menu and should not need separate keybinds.

## Docs

- `Docs/UserGuide.zh-CN.md`：怎么使用。
- `Docs/RulesAndPipelines.zh-CN.md`：规则怎么计算。
- `Docs/TestPlan.zh-CN.md`：后续测试动作。
- `Docs/Milestones.zh-CN.md`：当前完成/未完成列表。
- `Docs/DevelopmentGoals.zh-CN.md`：开发目标和下一步。
- `Docs/WorkshopModSurvey.zh-CN.md`：与 Workshop QoL mod 的功能对照。
- `Docs/Uninstall.zh-CN.md`：卸载和存档痕迹说明。
- `Docs/UpstreamEnergyCellReplacementBugReport.md`：可提交给游戏开发者的原版 Replace Cell partial-failure 报告。

## Repository Hygiene

Tracked:

- Source scripts.
- XML command/options files.
- Publish-time rule templates in `Config/rules` (no enabled personal item rules; liquids keeps documented manual defaults).
- A read-only configuration-location pointer in `Config/README.zh-CN.md`.
- Documentation.

Release hygiene:

- `Logs/`, `Config/state/` and retired `Config/rules/combat.json` are deliberately **not** ignored: they must remain absent, so an accidental reintroduction is visible in `git status` before publishing. Exact migrated byte backups live under Local.
- `.DS_Store`
- `bin/`, `obj/`, `ModAssemblies/`
- `*.dll`, `*.pdb`

## Next Work

1. Verify the completed master-gate and CommandEvent scope hardening in a disposable save.
2. Validate the completed autoget/pickup hardening against walls, doors, interruptions, other-mod vetoes, and action-energy traces.
3. Validate the completed Batch 4 charge, unload, Safe Stack, and common-liquid paths against vanilla vetoes, events, energy use, partial failures, and injected liquid faults.
4. Validate Batch 4A empty-trade-entry filtering and modern-TradeScreen bulk repair/recharge, including coexistence with Workshop `3395418832` and `3424547553`.
5. Rebuild marker/wiki/Tidy-trigger/Auto-dig behavior under the documented safety decisions.
6. Complete disposable-save and uninstall regression matrices.
