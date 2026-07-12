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
- Tidy Pack: six common pure liquids only, using one vanilla `MixWith` per transfer plus conservative vanilla `CheckStack` restacking. Unsupported liquids are ignored. The manual action remains available; one default-off setting can schedule a single run after a real playable-zone change or an eligible rest session.
- Local blueprint/XML item panel and item action, with a master switch and a default-off unidentified-item spoiler switch. Action creation, command handling, and final rendering each revalidate disclosure; Structured Preview and nested objects follow the same policy.
- Importance markers for unread books, unlearned data disks, low cells, merchants, legendary/ritual NPCs, quest/trainer/restock signals.
- Optional journal notes for important targets and current location.
- Mass Psychometry prompt from the vanilla ability only, with preflight confirmation, exactly one vanilla activation gate, post-gate replanning, live candidate revalidation, and vanilla learned-recipe state; no independent Preview/Run bypass.
- Two independent, default-off vanilla-message filters: exact ordinary-Watervine pass-by suppression and a three-turn same-context blocked-path deduplicator. External Qud Autopilot log deduplication remains a separate option.
- Autoexplore QoL: distant non-targeting hostile handling, stop reasons, and pre-explore preparation.
- Manual-bump Auto-dig assistance: when an eligible identified vanilla drill tool is in direct inventory, the first bump into an adjacent diggable wall runs the original `AutoEquip` transaction and stops; bump again to use the complete vanilla digging/Drill/Combat chain. It does not affect autoexplore and never restores the old weapon automatically.

Batch 4 inventory/liquid paths compile cleanly and pass 40/40 static/IL assertions; in-game veto, event, energy, partial-failure, and fault-injection matrices are still pending.

Batch 4A trade-entry and bulk-vendor-service paths compile cleanly and pass 38/38 static/reflection assertions. Their disposable-save, other-mod coexistence, price, partial-completion, input, and UI-refresh matrices still require in-game verification.

Batch 4B-0 has removed the fresh-install release blocker found by the 2026-07-12 maintainability audit: the current `liquids.json` packaged fingerprint now matches the shipped asset, and post-commit LKG/backup cleanup failures no longer misreport an already committed primary write as failed. Its isolated migration/write harness passes 50/50 assertions.

Batch 4B-1 is implemented and passes its 66/66 isolated/static assertions: settings now publish one cached private generation with deep-copy editing, source-SHA conflict protection, and explicit reload; repository entries are isolated by path and schema kind; migration readiness, core-directory setup, and logging no longer repeat their expensive work on stable hot paths. Synchronous automation requests reuse one explicit settings/rules/safety context and perform at most one hostile scan.

Batch 4B-2 is implemented. Charge passes 33/33 static assertions; Liquid/Tidy passes 37/37; the combined Safe Stack/Unload boundary harness passes 34/34. Manual Charge and Unload walk fixed candidate snapshots, Auto Charge remains capped at one vanilla action per turn, liquid uses one original `MixWith` without field rollback/process lock, and Safe Stack delegates compatibility to original `CheckStack` calls while retaining conservation diagnostics.

Batch 4B-3 is implemented and passes 72/72 isolated assertions, with the revised 4B-0 and 4B-1 regression harnesses still at 50/50 and 66/66. Legacy config migration is now per-file and idempotent: a valid Local target is authoritative, an invalid Local target is preserved byte-for-byte and withholds only that file, and completion markers are diagnostic only. Existing v1 reports/backups remain read-only while current evidence is written under `migration/v2/`. Hidden Legacy Options no longer gate runtime behavior, and settings v1/v2→v3 uses an exact raw backup plus source-SHA rechecks before the normal validated atomic writer. All production scripts compile against the current game assemblies with warnings treated as errors. That batch was not gameplay-tested when completed; later smoke loading does not yet make its migration matrix release-candidate ready.

Batch 5 markers, Zone Trade, and journal observation are implemented and pass 50/50 isolated assertions. Display formatting is read-only, reliable vanilla signals are shared, optional vanilla notes remain default-off, and transient state is isolated by the vanilla GameID. Real display, journal, zone-change, and third-party-mod behavior is still pending in-game verification.

Batch 6 Local Wiki/Psychometry is implemented and passes 66/66 isolated/source-boundary assertions. Unidentified disclosure is fail-closed unless the explicit spoiler switch is on, and Mass Psychometry is reachable only through the player's vanilla ability command. Modern/classic inventory return behavior, real Reality Distortion and ability behavior, Sundries coexistence, recipe save persistence, and uninstall behavior remain unverified in game.

Batch 7 message filtering/logger work is implemented and passes 56/56 isolated/source-boundary assertions, with all production scripts compiling against the current game assemblies. It removes global `Terse` toggling and the ineffective liquid patch, hides only exact ordinary Watervine objects without runtime seen/important/creature signals, patches the unique ordinary ground-blocked message call, keeps its process cache weak, and returns from exact external-log duplicates before formatting/allocation/file work. The later smoke session did not cover these filters; real UI/gameplay, Workshop coexistence, and long-session performance remain unverified.

Batch 8 zone/rest Tidy scheduling is implemented and passes 59/59 isolated/source-boundary assertions, with all production scripts compiling against the current game assemblies. Its one menu toggle remains default-off and does not affect the manual action. Real playable ZoneID changes and `r`/`r+`/`z` sessions with at least one player `PassTurn` can enqueue one process-only request; manual rest cancellation counts, while hostile/threat interrupts and successful positive player damage remove the rest reason. Pending work is consumed once at the next player turn before automation and is never retried; a busy AutoAct boundary consumes and skips it instead of replaying it later. One real zone-triggered Tidy smoke run completed, but the full zone/rest, interruption-ordering, inventory-result, and uninstall matrix remains unverified.

Batch 8A manual-bump Auto-dig assistance is implemented and passes 53/53 isolated/IL/source-boundary assertions, with all production scripts compiling against the current game assemblies. The current game build has exactly twelve matching `GameObject.Move` calls in `XRLCore.PlayerTurn`; only the first ten direct player-movement sites are wrapped, while the final two `CmdAttackNearest` sites remain vanilla. Any call-count/signature drift fails open. The first eligible bump delegates only to vanilla `AutoEquip`; once that transaction starts, success, decline, exception, and reporting/UI exceptions all stop the triggering Move. The next bump follows the unmodified vanilla wall-attack chain. AutoMove, Confused movement, AutoAct, autoexplore, contextual unequipped-tool attacks, and custom Digging/Drill parts remain outside the implementation. The later smoke session did not exercise Auto-dig, so real equipment, energy, wall, Drill, other-mod, and uninstall behavior remain unverified.

The local `main` branch is the game-test branch. Its manifest explicitly loads only `Scripts` and `XML`, so tracked harness source and ignored `Tools/**/obj` build products cannot enter the Caves of Qud mod compilation. A real restart confirmed that isolation, compilation, Harmony application, menu/bootstrap, saving, and a zone-triggered Tidy run. That session then exposed a macOS Mono/Rosetta failure in the old two-by-ref `CheckForAdjacent` Harmony wrapper; the wrapper and two redundant method patches are now replaced by one value-parameter item-event postfix. The current preflight sees 66 production C# files and two XML files, compiles with warnings as errors, and passes the dedicated 30/30 autoget regression harness. Real autoexplore after this hotfix remains to be retested.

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
- `Docs/MaintainabilityAudit.zh-CN.md`：过度安全/原子化复审和 Batch 4B 前向简化边界。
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

1. Re-enable the mod for a clean 66-script compile/Harmony restart, then exercise normal, adjacent, and AutogetOnly autoexplore paths for at least 100 turns with no old by-ref-wrapper exception signature.
2. Validate the completed Batch 5–8A marker, journal, Wiki, Psychometry, message-filter, Tidy, Auto-dig, Workshop-coexistence, and performance paths in disposable saves alongside the existing configuration, pickup, inventory, and trade matrices.
3. Complete disposable-save and physical-uninstall regression matrices before release-candidate status.
