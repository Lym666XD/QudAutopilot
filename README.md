# Qud Autopilot

Local Caves of Qud automation and quality-of-life mod.

Current version: `0.1.0`.

## What It Does

Qud Autopilot consolidates common QoL automation into one menu:

- Rule-driven pickup, zone loot, disassembly, buying, and selling.
- Trade UI helpers that select candidates but never confirm the trade.
- Equipment maintenance: reload, unload, and low/empty cell replacement.
- Tidy Pack: pure-liquid consolidation plus conservative Safe Stack.
- Local blueprint/XML item panel and local item action, no network wiki.
- Importance markers for unread books, unlearned data disks, low cells, merchants, legendary/ritual NPCs, quest/trainer/restock signals.
- Optional journal notes for important targets and current location.
- Batch Psychometry prompt and cooking ingredient hints.
- Autoexplore QoL: distant non-targeting hostile handling, stop reasons, and pre-explore preparation.
- Auto-digging is currently safe-paused; only carried drill-tool detection remains active.

## Design Rule

Default modules should not add Qud Autopilot custom objects, parts, effects, game systems, or object blueprints to saved game state.

Preferred state:

- Runtime Harmony/event patches.
- External JSON under `Config/rules` and `Config/state`.
- Logs under `Logs`.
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

## Repository Hygiene

Tracked:

- Source scripts.
- XML command/options files.
- Default rule templates in `Config/rules`.
- Documentation.

Ignored:

- `Logs/`
- `Config/state/`
- `.DS_Store`
- `bin/`, `obj/`, `ModAssemblies/`
- `*.dll`, `*.pdb`

## Next Work

1. Simplify pickup/disassembly/buy/sell rule UI.
2. Validate Trade UI buy/sell and Zone Trade.
3. Replace pickup-triggered Tidy Pack with a long-interval trigger.
4. Implement no-part direct wall digging.
5. Add optional vanilla message-log noise filtering.
