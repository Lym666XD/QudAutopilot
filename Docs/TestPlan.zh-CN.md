# Qud Autopilot 测试计划

更新日期：2026-07-11

本文件是安全重构期间的永久回归清单。测试 ID 与 `SafetyRefactorPlan.zh-CN.md` 一致；已经跑过一次的高风险场景也不得从这里删除。

## 1. 状态与证据规则

文档中的产品状态只使用以下语义：

- `implemented`：代码路径已经存在；不代表正确，也不代表已在当前游戏版本验证。
- `verified`：在明确记录的游戏 build、mod commit、配置 snapshot、测试存档和其他 mod 集合下，按本文件完成了测试并保留实际结果。
- `known limitation`：限制已经复现、边界已经公开，并且不会被写成“已完成”。
- `deferred`：出于产品范围或 API 安全性主动暂缓；保持关闭或不存在。

`not verified` 是证据状态：当前矩阵没有足够证据。它不能被旧会话中的“基本没问题”、未检查日志的启动，或旧测试 ID 的记录替代。

测试记录中的 `pass` 只表示一次明确观察通过，不自动把功能状态改为 `verified`，也不自动更新 Milestones。改变文档状态前仍需人工核对测试范围、日志和 commit。

## 2. Batch 0 冻结基线

基线 build、commit、文件清单和 SHA-256 记录在 `Docs/ValidationBaseline.zh-CN.md`。该记录只证明审计起点，不证明任何功能通过。

当前重构矩阵尚未执行，因此下表所有项目初始证据状态均为 `not verified`。旧 `test_matrix.json` 中的 `save_uninstall`、`trade_ui_vendor_junk` 等 ID 作为历史保留，但不满足新矩阵。

## 3. 每次代码批次的基础检查

### 3.1 静态检查

1. 确认 diff 只包含本批授权范围，没有删除或覆盖用户配置。
2. 编译当前游戏 API 目标；记录命令、退出码、警告和 commit。
3. 搜索新增的 `AddPart`、`RequirePart`、effect、ability、game system、对象 blueprint 或直接存档写入。
4. 搜索受影响 patch 的签名和本体调用方；确认 Harmony 参数与当前 build 一致。
5. 对配置和事务路径检查失败分支、异常清理及回滚。

静态检查通过不等于 in-game `verified`。

### 3.2 In-game smoke

只有在确认游戏进程状态并获得启动许可后执行：

1. 使用 disposable save 启动游戏，确认 `Player.log` 没有本批新增的 `MODERROR [Qud Autopilot]` 或 Harmony patch 失败。
2. 打开主菜单，运行 `Show status`、`Show config/log paths`、`Safety report`。
3. 运行有限范围的 `Audit save footprint`；记录它扫描到和没有扫描到的范围，不把它当作卸载证明。
4. 总开关关闭后重跑受影响的 vanilla baseline。
5. 执行本批对应永久回归 ID，并记录预期、实际和日志。

## 4. P0 永久回归矩阵

| 测试 ID | 最小场景与通过条件 | 当前证据 |
|---|---|---|
| `fresh_install_defaults` | 在空白本地配置目录启动；发布模板不得包含启用的个人拾取、拆解、买卖规则。 | 静态检查 pass：三个曾污染模板启用规则均为 0；空 Local 的游戏启动仍 `not verified`。 |
| `config_migration_preserves_user_data` | 分别准备已知模板、用户修改和 ambiguous 文件；dry-run 正确分类，先备份，未确认文件不移动、不覆盖、不删除。 | 当前用户迁移文件系统证据 pass：14/14 备份 hash、10/10 `ui_*` 规则、settings/profile 与 archive 已复核；游戏启动/幂等重跑仍 `not verified`。 |
| `master_switch_off` | 关闭总开关，逐项触发命令、Reactive Reload、探索、显示和交易 patch；结果与未加载 mod 的 vanilla baseline 一致，只允许状态/配置/卸载恢复入口。 | `not verified` |
| `command_single_dispatch` | 对方向、autoexplore、开容器和菜单命令计数；一个命令只进入一次最深 handler，不重复扫描或执行动作。 | `not verified` |
| `autoget_vanilla_veto` | 覆盖 hidden、异相、`NoAutoget`、玩家刚丢下、不可拿取、fungal vision 和模拟其他 mod veto；任何 vanilla `CanAutoget=false` 都不得翻转。 | `not verified` |
| `pickup_topology` | 覆盖同格、合法相邻、隔墙、关闭/打开门、绕路、目标消失、超重、敌人出现和用户中断；每个回调最多一个耗能动作，退出后清理状态。 | `not verified` |
| `charge_transaction` | 覆盖普通/堆叠 cell、损坏、锈蚀、EMP、socket 变化、事件 veto、能量不足和异常；使用原版事务，失败后 cell、socket、上下文和数量不变。 | `not verified` |
| `journal_display_reentrancy` | 开关 important note，重复查看显示名、换 zone、清理和重建；不得递归、重复写 note 或留下无法清理记录。 | `not verified` |
| `zone_trade_merchant_signal` | 使用 vanilla merchant、restocker、modded merchant、Mehmet、watervine farmer、同伴、玩家拥有生物和普通 Commerce 对象；只纳入可靠 merchant 正例。 | `not verified` |
| `hostile_scope` | 分别运行 autoexplore、butcher、harvest 和其他 AutoAct；忽略远敌只在真实探索上下文生效，返回值与 hostile 引用一致。 | `not verified` |
| `invalid_config_fail_closed` | 覆盖空 match、null match、缺 action、错误 action、坏 JSON、旧 schema、未知字段和越界值；受影响破坏性动作拒绝执行并指出 rule ID/原因。 | 纯逻辑/反射检查 pass；真实动作入口仍 `not verified`。 |
| `invalid_settings_profile_liquids` | 分别损坏 settings、profile、liquids；不得静默回落到更宽松默认值，允许只读诊断和恢复 last-known-good。 | schema 与 fail-closed 调用方静态检查 pass；游戏内故障注入仍 `not verified`。 |
| `liquid_transaction` | 在 split、移动、mix 和回滚各故障点注入失败；对象数量、总 volume、composition 与容器上下文守恒，首次失败后停止。 | `not verified` |
| `uninstall_default` | 默认设置存档：启用时保存，禁用和物理移除后依次加载、行动、换 zone、保存、重载并回访旧 zone。 | `not verified` |
| `uninstall_notes_legacy` | 测试 notes 已启用后清理的存档，以及含旧 CommandListener/旧 Dig 风险的迁移存档；移除后可读可存，notes 和意外 Dig ability 已核查。 | `not verified` |

### 4.1 Batch 1 文件系统证据（2026-07-11）

- 目标在 dry-run 前不存在：`Local/QudAutopilot`。
- dry-run：`Local/QudAutopilot/migration/v1/dry-run.json`。
- 原始备份：`Local/QudAutopilot/backups/legacy-import-v1/`；`shasum -a 256 -c manifest.sha256` 为 14/14 `OK`。
- active Local 中保留 5 条 pickup、3 条 disassemble、2 条 sell `ui_*` 规则；ID、enabled、action 和 blueprint 均逐项复核。
- legacy `IsEmpty` 计算字段和 autoget `safety` 字段只从 active 新格式移除；原字节仍在备份。
- 旧 test matrix 只归档到 `validation/history/`，旧日志只归档到 `logs/archive/`；combat、protected storage 和空全局 important-target state 没有 active 文件。
- 编译：使用游戏 `2.0.211.50` Managed 引用的 Roslyn 静态编译通过；反射测试覆盖严格 schema、默认 builder 和三份发布模板，全部通过。
- 尚未因此把对应项目标为 `verified`：仍需空 Local 启动、第二次迁移幂等、坏配置真实动作以及 Workshop 替换后的游戏内测试。

## 5. P1 永久回归矩阵

| 测试 ID | 最小场景与通过条件 | 当前证据 |
|---|---|---|
| `settings_single_source` | Options、外部 settings、旧值迁移、菜单显示和实际 feature gate 一致；不存在不可操作但暗中生效的默认开关。 | `not verified` |
| `wiki_disclosure_boundary` | 已理解/未理解物品分别测试普通模式和 spoiler toggle；关闭时 context action、直接命令和最终 renderer 都不能泄露完整 blueprint/XML。 | `not verified` |
| `psychometry_activation_gate` | 覆盖 confused、cooldown、Reality Distortion、能力不可用、空候选、过难对象、已知对象和 recipe 缺失；批量入口保留原版激活限制。 | `not verified` |
| `marker_signal_matrix` | merchant、restocks、trainer、ritual、active quest、quest-giver 分别准备正负例；没有可靠信号时不猜测，显示路径不写对象状态。 | `not verified` |
| `footprint_loaded_scope` | 检查 blueprint、递归库存、journal 前缀、当前 zone 和 loaded systems；报告明确列出 unloaded zone 等未覆盖范围。 | `not verified` |
| `protected_storage_retired` | 旧 true 状态被安全关闭，运行时不再创建新文件或 hook 行为；需要的兼容清理入口仍可用。 | `not verified` |
| `tidy_event_trigger` | 手动按钮始终存在；默认关闭 toggle；真实换区及 `r`/`r+`/`z` 完成或手动取消后各触发一次；普通 Wait/Make Camp/读档/同 zone 不触发；敌对打断清 pending。 | `not verified` |
| `autodig_vanilla_fallback` | 背包工具通过原版装备事务处理：第一次 bump 只装备并只耗一次动作，下一次 bump 走完整 vanilla Digging/Drill/Combat；不自动换回武器。 | `not verified` |
| `autodig_context_spike` | 仅在实验 gate 开启时测试 readiness、charge、EMP、损坏、能量、异常清理、装备槽和卸载；若无法满足则状态为 `deferred` 或回退，不用伪造 pass。 | `not verified` |

## 6. 临时 `safe-paused` 验证

Batch 0A 后必须单独证明：

- 自动换电池可预览但不能进入旧手写 replacement；cell 和 socket 不变。
- important-target note 自动写入被封锁，note 清理仍可用。
- 未验证的液体 transfer 不可从自动或手动入口触发；Safe Stack 等已允许子步骤必须在 UI 中明确区分。
- enabled 但缺精确 action 或有效 match 的规则被拒绝；规则文件本身不被删除或重写。
- UI、状态和日志使用 `safe-paused`，不得显示为执行成功或正式修复。

这些封锁通过只证明危险入口暂不可达，不满足对应正式事务测试。

## 7. 卸载测试存档矩阵

永久维护三类 disposable save：

1. 只使用默认设置；
2. 曾启用 important/location 两类 vanilla journal note，并执行清理；
3. 含旧 `QudAutopilot_CommandListener` 或旧 Auto-dig 风险的迁移存档。

每类均执行：启用时保存；禁用后加载、行动、换 zone、保存、重载；物理移除后重复；回访多个曾加载的旧 zone。记录 vanilla journal 残留、Dig ability、加载警告和 `Player.log`。有限 footprint scan 不能替代此矩阵。

## 8. 记录格式

```text
测试 ID：
日期和时区：
游戏 build / Unity：
mod commit：
测试存档类型：
启用的其他 mod：
配置 snapshot / 相关文件 hash：
角色、zone 和对象 blueprint：
动作与故障注入点：
预期：
实际：
日志文件与片段：
结果：pass / fail / blocked / needs retest / note only
备注：
```

游戏内 `Test matrix helper` 可以把手动观察写入外部 `Local/QudAutopilot/validation/test_matrix.json`。它只接受当前永久测试 ID；旧 ID 记录只进入 `validation/history/`，不计入当前矩阵。Helper 已移除自动改写 `Docs/Milestones.zh-CN.md` 的入口；JSON 中出现 `pass` 也不能直接产生文档完成状态。
