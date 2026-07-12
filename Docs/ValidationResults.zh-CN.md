# Qud Autopilot 安全重构验证结果

更新日期：2026-07-12

本文件保留可提交、非存档专属的验证摘要。它与本机 `Local/QudAutopilot/validation/test_matrix.json` 分开：后者保存手动观察，本文只记录能够复核的构建、静态断言和后续受控游戏测试结果。

## 环境

- 历史实施分支：`refactor/safety-hardening`；当前游戏测试分支：`main`
- 审计基线游戏 API：Caves of Qud `2.0.211.50`
- 当前编译目标：Caves of Qud `2.0.214.66`，`Assembly-CSharp.dll` SHA-256 `e1b44f36566b03811d138c30e8e20175b6463e2f6f8c2be30069688ed8dd651d`
- Unity：`6000.0.77f1`
- 实施基线：`76dea33a96f890adc485ad7262b39878a403f10a`
- 详细起点 hash：`Docs/ValidationBaseline.zh-CN.md`

## Batch 0

状态：静态验证通过；没有运行 gameplay 测试。

- 使用 .NET SDK 8.0.127 Roslyn `csc.dll`，引用游戏 `Managed` 目录的 Mono/netstandard、Assembly-CSharp、Harmony、Newtonsoft.Json 和 Unity assemblies。
- 编译输入：`Scripts/*.cs`。
- 编译输出只写 `/tmp/QudAutopilot.Build`。
- 结果：退出码 0，无编译错误。
- 当时的永久 Test Matrix：24 个 ID，大小写不敏感唯一；Batch 4A 后当前矩阵为 28 个。
- `AutopilotTestMatrix` 不再引用或写入 Milestones 路径。

## Batch 0A

状态：历史静态验证通过；当时的游戏内 `safe-paused` 行为没有验证。Charge/liquid 固定封锁现已由 Batch 4/4B 正式路径取代，important-target note 固定封锁也已由 Batch 5 独立 observation 架构取代；下表仅保留历史断言证据。

对编译产物执行的反射断言：

| 断言 | 结果 |
|---|---|
| Charge execution gate 为 safe-paused | pass |
| Important-target note creation gate 为 safe-paused | pass |
| Liquid transfer gate 为 safe-paused | pass |
| `match:null` 不构成有效规则约束 | pass |
| 只含空白字符串的 match 不构成有效约束 | pass |
| 非空 blueprint constraint 有效 | pass |
| 负 tier 单独存在不构成有效约束 | pass |
| 非负 tier constraint 有效 | pass |
| 当时永久矩阵含 24 个 ID | pass（Batch 4A 后当前为 28） |
| 永久矩阵 ID 唯一 | pass |

附加静态检查：

- Display marker 不再调用 `AutopilotImportantTargets.Observe`。
- 在 Batch 0A 对应提交中，`JournalAPI.AddMapNote`、charge `SetCell`、liquid `Split/MixWith` 的旧 mutation 代码仍保留但由独立 gate 阻止；这是一条历史证据，不描述当前 Batch 4 源码。
- Preview 与 Safe Stack 路径未被删除。
- `git diff --check` 无空白错误。

这些结果只证明临时封锁在 Batch 0A 对应编译产物中存在，不替代 `charge_transaction`、`journal_display_reentrancy` 或 `liquid_transaction` 的正式验收，也不描述当前 Batch 4 执行状态。

## Batch 1（历史 v1 迁移证据）

状态：实现、静态编译和当前主机迁移复核通过；游戏内启动、动作与幂等回归仍是 `not verified`。

本节保留首次 v1 迁移当时的路径、hash 和 crash 边界，不把后续实现倒写为当时证据。当前迁移器只读保留这些材料；4B-3 的逐文件 v2 语义见本文后部。

- 可变配置根目录改为 `DataManager.LocalPath("QudAutopilot")`；初始化期不可用时不回退到 mod 目录。
- rules/settings/profile/liquids 使用严格 JSON schema：1 MiB、深度 32、重复/未知字段、类型、范围、ID、action 和有效约束检查。
- primary 无效时返回 `Invalid`；LKG 有单独显式读取入口，不参与破坏性动作的静默 fallback。
- settings 无效时返回全部关闭的进程内 safe-pause snapshot；profile 无效时规则加载停止；liquids、charge、unload 配置无效时报告 blocked。
- 写入采用同目录临时文件、flush、原子替换、单份备份和有效配置 LKG；迁移备份是逐字节复制并再次校验 SHA-256。
- importance-target state 使用 `state/<GameID>/`；无 GameID 时不读取上个存档目录，也不写文件。
- 三份发布模板当前 enabled rules 均为 0；`combat.json` 从发布索引退役。

当前主机迁移证据：

| 检查 | 结果 |
|---|---|
| dry-run 前 Local target 不存在 | pass |
| legacy backup manifest | 14/14 SHA-256 pass |
| pickup/disassemble/sell 个人规则 | 5/3/2，共 10 条逐项保留 |
| automation settings/profile | strict schema pass |
| legacy test matrix/log | history/archive hash 与源一致 |
| combat/protected/global important target | 未创建 active 文件 |
| Roslyn 全 Scripts 编译 | exit 0 |
| strict schema / builder / template 反射断言 | 全部 pass |

尚未解除的边界：完成标记和现有 Local 配置必须在实际游戏 bootstrap 中读取一次；fresh-install 空目录与第二次迁移零变化仍要在 disposable 环境验证。

Crash 边界：正常 TOCTOU 路径已使用确认指纹、immutable snapshot 和 post-snapshot backup 收口；但若 A 已应用、后到 B 已备份，进程又在完成标记落盘前崩溃，下次会安全地停在 A/B conflict，需要人工审阅。两份来源和目标均保留；当前不宣称 applied-snapshot journal 级 crash-idempotence。

## Batch 2（历史实现，迁移语义已由 4B-3 取代）

状态：实现与静态验证通过；总开关、patch 作用域、旧设置迁移和 UI 行为仍需游戏内验证。

实现边界（以下保留 Batch 2 当时的真实证据；当前逐文件迁移、Legacy Options 只读诊断和 settings v3 升级见 Batch 4B-3）：

- 新增统一 `AutopilotFeatureGate`；Options 尚未初始化时 fail closed，总开关关闭时 gameplay policy 全部拒绝，只保留明确的配置、诊断与清理 recovery 入口。
- `CommandEvent.Send` 只 patch 当前 build 的两个最深 ref-bool overload；移除外层 wrapper patch，custom command 先路由，vanilla autoexplore/移动辅助随后按 feature gate 判断。
- `ExtraHostilePerceptionEvent.Check` 只在 `AutoAct.IsAnyExploration()` 时应用；覆盖 autoexplore 及其嵌套 vanilla autoget，不扩散到独立 autoget、butcher 或 harvest。忽略时同步更新 `Hostile`、`PerceiveVerb`、`TreatAsVisible` 和 `__result`。
- Reactive Reload、autocharge、TradeScreen、display markers、Local Wiki item action、location notes 和 important-target observation 的 reactive 入口补上统一 gate。
- automation settings 升为 v2；Options 只继续承担 8 个 XML 中真实注册的全局项，行为开关由外部 settings 和主菜单管理。
- 一次性 legacy Options migration 只迁移历史上确实由 Options 提供的 autoget hook、pickup 后拆解和 scrap-key 标准化三个显式值；捕获异常或非法值都不写完成标记、不改目标设置。其他退役隐藏值只记录，不覆盖外部 settings 权威。
- legacy 文件迁移先对全部候选完成严格解析、目标 hash 冲突检查和内容寻址备份；任一候选失败时本轮不写 active target（诊断报告/备份除外）。确认操作绑定玩家刚看到的 pending-hash 指纹；phase 2 只从已验证 backup/immutable snapshot 写，并在每次写入前和完成标记前复核来源。确认快照写入后才出现的新字节会保留原文件、另做内容寻址 backup 并明确标为未应用；备份失败才拒写完成标记。已精确写入的目标可幂等续跑，目标内容不同则拒绝覆盖。
- settings v1 到 v2 使用独立、可恢复的 schema migration；保存前检查来源 hash，外部文件在编辑期间变化或消失时拒绝覆盖。
- Protected Storage 活跃实现、runtime hook、active path 和新文件创建已移除；旧命令只显示退役状态，旧文件只参与 migration/backup。
- Local Wiki custom inventory command 在原版 handler 前消费，避免新增 `InventoryActionsQudAutopilot_LocalXmlWiki` 等物品属性；卸载准备会在 loaded scope 清理旧 footprint。

静态/反射断言：

| 断言 | 结果 |
|---|---|
| FeatureGate pre-init/master/recovery/player 边界 | pass |
| recovery 与 gameplay command 分类 | pass |
| CommandEvent 目标恰为两个 ref-bool overload | pass |
| hostile 返回契约与阈值/追击/Brain 负例 | pass |
| Protected Storage 活跃类型不存在 | pass |
| Local Wiki handler 为 Prefix、无 Postfix | pass |
| settings v2 与当前 Local 配置 strict schema | pass |
| Roslyn 全 Scripts 编译 | exit 0，0 warning |
| 反射/纯逻辑测试 | 83/83 pass |

未验证：尚未启动 Caves of Qud；`master_switch_off` vanilla 对照、一次命令运行时计数、非 exploration AutoAct、Trade UI、现代/经典 inventory 返回以及旧 Options 首次迁移均保持 `not verified`。

## Batch 3

状态：实现；旧方法级 patch 已在真实游戏复现卡死并替换。当前 hotfix harness 30/30、全 Scripts 编译通过，修复后 gameplay 待验证。

实现边界：

- 删除对 `GameObject.CanAutoget()`、全局 `ShouldAutoget()` 以及三个 `AutoexploreObjectEvent` 决策方法的 Harmony 修改。规则只在 `GameObject.HandleEvent(AutoexploreObjectEvent)` exact item return 后收紧/补充 `Autoget` 命令；Postfix 无 by-ref 参数且不接触原版返回值。
- 每次补充偏好前 fresh 调用 `CanAutoget()`；返回 false、抛异常、autoexplore suppression 或配置无效时均不放宽。deny 不删除 `Open` 等其他命令。
- vanilla autoget 永远拒绝 `DroppedByPlayer`；`PickupPlayerDropped` 仅用于玩家主动运行的 Nearby/Zone Pickup 固定规则 snapshot。
- Nearby 与 Zone Pickup 共用单步 `OngoingAction`。一次 `Continue()` 最多执行一个原版 `TakeObject(..., EnergyCost:null)` 或一个 `AutoAct.TryToMove(..., AllowDigging:false)`；打开门后不在同一 callback 再移动/拾取。
- 立即拾取只接受同格或相邻格，并通过本体 `Inventory.GetInteractableObjects` 与 flight reach；执行前重新检查 capability、owned/important/stasis/temporary、allow/deny snapshot、负重和 topology。
- action 不再使用全局 `PlayerAvoid`，不再把自己赋回 `AutoAct.Action`；目标、路径、door 与状态由 action 自己持有，所有结束路径汇入幂等 finalizer。
- `TakeObject` 内同步中断会延迟 finalization；事务 finally 先按返回值、直接 holder 或同 blueprint 直接背包数量差结算真实 transfer，再发送一次部分完成 hook。
- 目标引用去重，一个目标最多一次 pathfind；预算硬限制不超过初始目标数。目标移动或路径失效时 skip，不做无界重算。
- carry limit 的不可用 max、非法数值、溢出和 API 异常均 fail closed。
- autoexplore prep 使用禁止 player-dropped 的专用 policy；pickup AutoAct 一旦开始就消费本次 `CmdAutoExplore`，防止 action 被同一命令覆盖。只有玩家主动 Nearby/Zone 路径能使用该 consent，且候选逐项标记。
- item-event postfix 用局部值计算并在 true 时一次性提交；false/throw 保持事件字段，异常不外逸，thread-static reentry guard 由 finally 解锁。非 Autoget command 和 retry 语义保持不变，action-property budget 只由原版评估。
- pickup finalizer 中旧的同步批量 auto-disassemble 暂时 `safe-paused`；它不能借 after-pickup hook 突破一个 callback 一个耗能原版动作。

静态结果：

| 检查 | 结果 |
|---|---|
| Roslyn 全 Scripts 编译 | exit 0，0 warning |
| Batch 3 历史反射/纯逻辑断言 | 40/40 pass（旧 ref target 结论已由实机否定） |
| Batch 3 item-event hotfix harness | **30/30 pass** |
| Autoexplore Harmony target | `GameObject.HandleEvent(AutoexploreObjectEvent)`；两 value 参数、无 `__result` |
| 禁止全局 Can/Should patch、自我 Resume、PlayerAvoid、允许挖掘 | source/metadata 断言 pass |
| `git diff --check` | pass |

未验证：旧 65-script build 已完成真实 smoke 启动，但当前 66-script hotfix 尚未复测。墙/门/绕路/飞行/`PathAsBurrower`、真实 vanilla 和其他 mod veto、敌人或用户中断、能量 trace、运行中关闭总开关，以及 100 目标 pathfinding 计数均保持 `not verified`。

## Batch 4（历史实现，事务细节已由 4B-2 取代）

状态：实现、全量静态编译和 40/40 IL/源码/模板断言通过；没有启动游戏，所有 runtime 事务矩阵仍是 `not verified`。

实现边界：

- Charge 每次 `Run` 或自动触发最多提交一次原版 `InventoryActionEvent.Check(... ReplaceSocketCell ..., ObjectTarget: replacementStack)`；执行前补做 direct-target 路径缺失的 `CanBeSlottedEvent`，stack `Count` 作为 preview 容量，最终以 socket 和剩余 stack Count 结算。
- Charge 与 AutoCharge 不再直接 `SetCell`、拆 stack、移动 cell 或额外 `UseEnergy`。原版 Replace Cell 的已知 partial-failure 不由 mod 手写回滚；false、异常或后置不符会 blocked 并停止。上游分析见 `Docs/UpstreamEnergyCellReplacementBugReport.md`。
- Safe Stack 每个重新验证的 source 最多调用一次原版 `GameObject.CheckStack()`；每次调用后立即检查 direct-inventory 总单位和 stack reduction。veto/false 且无变化可继续；异常、不守恒或异常 reduction 首错停批，不直接写 Count 或销毁对象。
- Ammo unload 使用完整原版 `UnloadMagazineAmmo` inventory action。Cell unload 使用无 UI 的原版 `EnergyCellSocket.AttemptRemoveCell` 子事务，保留其 remove veto、能量和 stack 链，但不会产生 Replace Cell 外层 `BeforeReplaceCell`、`CellChangedEvent`、`AfterInventoryActionEvent`/owner-after 事件；这是公开的 `known limitation`，不是完整 action 的声明。
- liquid planner 只有 `water`、`blood`、`oil`、`honey`、`cider`、`acid` 六个 hard-allowlisted ID；其他 ID 在建立 group/transfer preview 前统一忽略，配置不能放宽。
- 每笔 liquid transfer 不在调用方预拆分，只调用一次原版 `LiquidVolume.MixWith(... Amount, UseTempSplit:false)`；执行范围限于 plain vanilla storage source、plain storage 或受限 liquid-cell target。事务记录 volume/composition/context/parts/effects/physics，失败恢复 snapshot；恢复失败后锁定本进程后续 liquid transfer。同次 Tidy 在 liquid blocked 后不继续 Safe Stack。

静态结果：

| 检查 | 结果 |
|---|---|
| Roslyn 全 `Scripts/*.cs` 编译 | exit 0，0 warning |
| Batch 4 编译产物 IL、源码与模板断言 | 40/40 pass |
| Charge/Safe Stack/Unload 直接 mutation 禁令 | pass |
| 六 common liquid hard allowlist、单 `MixWith`、无 caller `Split` | pass |
| Tidy liquid-blocked 停止链 | pass |
| 永久 Test Matrix 26 个唯一 ID、17 个 P0 | pass |
| `git diff --check` | pass |

当时未验证：真实 Replace/Unload/CheckStack/MixWith 的 veto、能量、声音、事件计数、堆叠对象身份、第三方 mod handler、异常/partial failure、liquid fault adapter 与 rollback process-lock。4B-2 已删除 fault adapter 与 rollback process-lock；其当前静态证据见后文，gameplay 结果仍不得由静态断言推导。

## Batch 4A

状态：D-07 空交易入口过滤与 D-08 商人批量维修/充能已实现；全量静态编译和 38/38 schema/源码/反射断言通过。没有启动游戏，交易 UI、真实对象事务与 Workshop 共存仍是 `not verified`。

实现边界：

- settings 升为严格 v3，新增 `hideEmptyTradeConversationOption=false`、`bulkVendorServices=false`、`confirmBulkVendorServicesPrice=true`。v1/v2 来源按来源版本和 SHA-256 保存逐字节精确备份，再经 prepared → atomic save → complete 报告升级；中断后的 v3 会核验源备份并补写 recovered-complete 状态。
- D-07 只在原版 `CanTradeEvent.Check=true` 后、Actor 为玩家且最终 Trader 非 player-led 时收紧结果。逐项 `ValidForTrade` 观察不建立交易列表、不调用 `Seen()`，尊重 `AllowTradeWithNoInventoryEvent`；任何异常 fail-open。本功能会让步给 `3395418832` / `yourenotadromad`。
- D-08 只注册现代 TradeScreen screen-wide 动作，默认 `Shift+R` / `Shift+C`；经典 Trade UI 和选中单件物品语义不扩展。外部 `3424547553` / `repairall` 活跃时移除我方按钮与 handler。
- 玩家候选树包含可见直接背包、装备和可见嵌套容器，引用去重并限制为深度 12 / 4096 对象。hidden、natural/default body、installed cybernetics 和不再由玩家持有的对象不提交。
- 稀有、未知、混合液体以及声明使用非 common 液体的 liquid-fueled cell 只做排除判定，不进入维修/充能候选、估价或事务。
- 维修 preview 以无缓存等价计算避免写 vanilla `RepairCost`；执行重取商人技能，并按原版 `UseDrams → GiveDrams → sound → RepairedEvent` 顺序提交。
- 充能逐单位保存 `SplitStack(1)` remainder，覆盖 stack 全部单位；socketed cell 必须是单对象。每个单位重验商人技能、识别等级和持有关系；每个可充部件再重验 parent、charge amount 与余额。首个未知异常或水不足停批，不回滚已完成项。`UseDrams` false/throw 保守标记 possible-partial，并尽力按前后水量记录实际消耗。

静态结果：

| 检查 | 结果 |
|---|---|
| Caves of Qud `2.0.211.50` 全部 Managed 引用、C# 9、56 个 `Scripts/*.cs` | exit 0，0 warning |
| settings v3 strict/default/v2 compatibility/fail-closed/migration source assertions | pass |
| Test Matrix 28 个唯一 ID、18 个 P0；`trade_prompt_availability` 为 P1 | pass |
| D-07 无 `TradeUI.GetObjects`/`Seen`，ScreenMode finally 恢复 | pass |
| D-08 无新增 transpiler、无 popup suppression、遍历与液体边界 | pass |
| repair 原版顺序、stack remainder、socketed stack 排除、partial 报告 | pass |
| Trade command、screen-wide menu、窄 HandleMenuOption 分发、dispatch/refresh | pass |
| Batch 4A harness | 38/38 pass |

本轮只读取当前本地 v2 `automation_settings.json` 做 strict-schema 检查；其 SHA-256 始终为 `9623243cb10e3efce2f2a0d8600081934f0e720cffe4d4382e501736f484c5fe`，未提前触发真实 v3 迁移。鼠标/手柄 menu element 是否可达、`Shift+R/C` 输入、对话动态补货、真实维修/锈蚀/未鉴定、stack/capacitor/socket、余额不足/异常、UI 重建、两个 Workshop 单独与共存、禁用和物理卸载均需 disposable-save 实测。

## Batch 4B 维护性复审（只读历史基线）

状态：2026-07-12 完成源码、历史提交和当前 2.0.211.50 原版事务边界的只读复审。本节保留实施前基线；当时没有修改源码或启动 Caves of Qud，后续 4B-0 实施结果见下一节。

可复核证据：

- 审计锚点为 `9e65136`；安全重构起点约 19,035 行 C#，当前约 28,320 行。增长同时包含新功能，行数本身不等于失败。
- **审计时 P0 静态 fail：**`AutopilotConfigMigration.BuildCandidates()` 中 liquids known-published SHA 为 `ed4b9f9a...3ae2929`，当前 `Config/rules/liquids.json` 为 `bfb8b499...663f61`。无 completion marker 时当前官方模板会进入 approval 路径，全局 preflight 不初始化 defaults。
- `AutopilotAutomationSettings.Current` 的每次 getter 均重进 `Load()`；底层 snapshot cache 命中后仍存在语义空检查、反序列化、Normalize 和 migration-report 检查。`ValidEmpty` 没有区分调用方。
- `AutopilotLog.AppendLineLocked()` 每条落盘日志均调用 `EnsureDirectories()`，而后者每次尝试创建 core/backup/migration/archive/history 等 13 个目录。
- `AutopilotLiquidTransaction` 的 snapshot 记录并恢复 LiquidVolume/parts/effects/Physics/context 内部字段，但不能撤销已发事件、声音、伤害或第三方 handler 状态。每 transfer 两次 preflight，批次约为 `1 + 2T` 次 safety scan。
- Charge 一次 AutoCharge 最多可重复三次安全扫描；Safe Stack 在原版 `CheckStack()` 前做多轮 grouping/target scan；Unload 扫全背包但第一个 action 后立即返回。
- Batch 4A 的逐项提交/首错停批/不回滚方向与原版风险模型一致；但 preview 复制了原版 repair-cost 生成算法，存在版本漂移风险。
- Batch 4B-2 的独立 vendor 维护小步已删除该复制算法；当前 preview/execution 统一调用原版 `IsRepairableBy` 并接受 vanilla repair-cost cache。Batch 4A 的 38/38 仍只作为历史证据，修订后源码已通过全 Scripts C# 9 编译，真实交易对象仍待游戏内验证。

决策结论：不整体 revert 或重写旧提交；保留 Local 路径、严格 schema、单文件原子写、精确备份、FeatureGate、原版 veto/API 和稀有/未知/混合液体硬排除。Fresh-install 修复、snapshot cache、原版风险等价事务和 per-file 幂等迁移随后已在 4B-0 至 4B-3 的独立小步中前向实施。完整范围见 `Docs/MaintainabilityAudit.zh-CN.md`。

Batch 4 的 40/40 和 Batch 4A 的 38/38 作为历史证据保留，但 Batch 4B 实施后必须以修订后用户可见契约重新建立静态与游戏内证据。

## Batch 4B-0 Fresh-install 与 primary/LKG 结果语义（历史迁移器证据）

状态：2026-07-12 实施完成；全 Scripts 编译和隔离配置 harness 通过。未启动 Caves of Qud，不标记 gameplay `verified`。

本节保留 4B-0 当时全局迁移器的 50/50 证据。4B-3 后 completion fast path 已被 marker 仅诊断的逐文件分析取代；修订版 4B-0 回归仍为 50/50，当前语义见 4B-3。

实施结果：

- `Config/rules/liquids.json` 当前 SHA-256 与 migration known-published 指纹均为 `bfb8b499f024ae95f39c965683ded00fdc1c530cd32d96d88a96a66973663f61`。
- 不使用“运行时自动信任当前文件”的宽松修复；修改过的 legacy liquids 仍分类为 ambiguous，要求与报告绑定的精确 pending fingerprint。
- `TryWriteValidatedJson` 的 primary 与 LKG 已拆分为两个结果边界。Primary 成功后立即失效缓存并设置 `written=true`；LKG 失败仅记录 best-effort warning，日志自身失败也不能改写 primary 结果。
- 无 gameplay、交易、背包或存档类型变更。

隔离 harness：

| 检查 | 结果 |
|---|---|
| 空 Local + 无 marker，buy/unload/charge/liquids 官方指纹 | pass |
| malformed / wrong-version / `verified=false` marker | pass |
| 已有有效 Local target 原字节保留 | pass |
| 修改 legacy 精确备份、stale fingerprint 拒绝、新指纹确认后迁移 | pass |
| 损坏 legacy 精确备份且 fail closed | pass |
| completion marker 二次启动 fast path 幂等 | pass |
| LKG 目录故障时 primary `true/true`、warning、后续刷新 | pass |
| primary 不可写时 `false/false` 且错误定位 primary | pass |
| 总计 | **50/50 pass** |

编译：Caves of Qud `2.0.211.50` Managed 引用、C# 9、全部 `Scripts/*.cs`，exit 0、0 warning。`git diff --check` pass。Harness 仅在 `/tmp/qud-autopilot-4b0-*` 复制树下运行并清理，未读写真实 `DataManager.LocalPath("QudAutopilot")`。

## Batch 4B-1 运行时快照与 guard 去重

状态：2026-07-12 实施完成；隔离 harness、全 Scripts 编译和源码形状断言通过。没有启动 Caves of Qud，不标记 gameplay `verified`。本节记录 4B-1 当时的边界；4B-2 与 4B-3 后续已分别实施。

Settings/repository/readiness：

- `AutopilotAutomationSettings` 只发布一份线程安全、完整验证的私有 settings generation。运行时读者共享该代；菜单编辑使用深拷贝，未保存的嵌套集合不会泄漏，保存继续用来源 SHA 拒绝覆盖并发外部修改，成功后发布另一份私有 clone。
- 稳定 settings 读取不再重复 strict parse、反序列化、Normalize 或 migration readiness parse。有效→无效会发布全关闭的负缓存代；文件修复后整体替换。显式 reload 能发现外部工具保留同长度、同 mtime 的修改。
- `AutopilotConfigRepository` cache key 为完整 path + `AutopilotConfigKind`，有效和无效内容均在 read/validate 前后 fingerprint 一致后才按 observable generation 发布；临时 I/O/replace race 不负缓存。`ValidEmpty` 已删除，同一路径不能复用另一 schema kind 的结果。
- Migration completion 与 Legacy Options report 使用 path + existence + length + mtime fingerprint cache。稳定有效/无效 generation 只验证一次；路径/stat/read/validator 临时故障不永久负缓存，写入成功和显式 config 检查会失效 readiness cache。

Path/logger：

- `EnsureDirectories()` 按当前解析的 Local root 缓存 core runtime/rules/state 初始化；Local root 变化会建立新 core。logs、backups、migration、validation/history 等专用目录由各自写入路径按需建立。
- Logger 用同一个 gate 串行化 session、clear 和 append；只有同线程递归写被抑制，不会把另一个并发 writer 当作递归丢弃。并发 cold start 只写一个 session header；缓存日志目录被外部删除时，下一次 append 重建并重试一次，也会跟随 Local root 变化。

Request snapshot：

- 新的 `AutopilotSafetyContext` 是显式、非 ambient/thread-static 的 immutable request snapshot，固定 actor、feature gate、execute/preview、settings generation、安全模式、安全报告与 block reason。
- Charge（含阈值/最小收益）、Auto Charge、Unload、Liquids/LiquidTransaction、Safe Stack、Tidy Pack 与 Disassemble 复用同一 request context。Tidy 一次 capture 后传给 liquids/stack；Auto Charge 传给 Charge；liquid 的多次对象 preflight 不再重做全局扫描。
- Pickup `OngoingAction` 每次真实 `Continue()` 新建 context 并传给目标重验，不跨回合复用旧 hostile 结论。Autoget/Pickup、inventory advisor 与 blueprint simulation 的同一决策也固定同代 settings/rules/profile；profile 保存会主动失效 autoget snapshot，临时 rule/profile 读取失败只短期负缓存并限频报告。
- 对象 validity/identity/holder/socket/volume/post-veto、actor stasis/frozen、topology 和当前阈值等即时重验保留。执行且 Safe Mode 开启时，每个上述同步 request 最多、正常路径恰好一次 hostile `Assess`；Preview 为 0。
- 菜单/command router 仍可先做一次廉价 `CanRun` 预检以即时显示 disabled 提示；实际模块边界再把 feature gate 固定进 context。该 UI 预检不读取 settings/rules，也不重复 hostile scan，因此没有为消除它而扩大 router/delegate 重构。

隔离 harness：

| 检查 | 结果 |
|---|---|
| settings 并发 cold publish、1000 次稳定读取、编辑深拷贝、SHA 冲突、save/reload/负缓存 | pass |
| repository path+kind 隔离；readiness 稳定正/负缓存、显式失效、路径/指纹变化和临时错误重试 | pass |
| core/专用目录边界、Local root 切换、8×100 并发日志、单 session、目录删除恢复 | pass |
| SafetyContext feature/settings/hostile 调用计数、无 ambient storage、13 个显式 capture 与嵌套复用 | pass |
| Batch 4B-1 总计 | **66/66 pass** |
| Batch 4B-0 回归 | **50/50 pass** |

编译：Caves of Qud `2.0.211.50` Managed 引用、C# 9、全部 `Scripts/*.cs`，exit 0、0 warning。`git diff --check` pass。4B-1 文件系统测试只使用 `/tmp/qud-autopilot-4b1-*` 并清理，没有读写真实 Local。真实 DataManager 生命周期、logger 并发、OngoingAction turn 边界、hostile scan trace、菜单保存冲突和坏配置修复仍需 disposable-save/性能验证。

## Batch 4B-2 原版风险等价事务

Charge 子步已完成：手动 Charge 逐项处理规划候选，Auto Charge 每回合最多提交一个原版 Replace Cell action；每个候选只尝试一次，普通 stale 可跳过，请求级错误或原版 false/异常/最小 socket 结果失败会首错停批。报告保留已完成数与 `possible-partial`，不重试、不手写拆 stack/socket/cell/能量，也不再要求 blueprint、charge、Count 与 context 精确同形。

Liquid/Tidy 子步已完成：collection 只接受六种 common ID 且当前 registry definition 必须属于原版 assembly；同名 mod replacement、其他 ID、混合与稀有液体均不进入 preview。每笔只有一次显式 `AllowLiquidCollectionEvent` 和一次原版 `MixWith(... Amount, UseTempSplit:false)`，无 caller split、字段 snapshot/restore、手写 rollback、fault adapter 或 process lock。失败首错停批并保留已完成计数；Tidy 的 Safe Stack 因排除所有液体对象而独立运行。

Safe Stack 子步已完成：候选按 ordinal blueprint 线性分桶，不再调用 `SameAs` 预分组或逐 source 扫全背包；每次原版 `CheckStack` 前要求计划 bucket 仍有第二个 live safe peer。每次调用后观察 direct-inventory 总单位与 stack reduction，异常/不守恒/返回矛盾首错停批并保留原版结果；不写 Count、不销毁、不回滚。

Unload 子步已完成：执行前固定 ammo/cell 候选快照，逐项重验后调用完整 `UnloadMagazineAmmo` action 或 `AttemptRemoveCell` 子事务。普通 stale 跳过；false、异常、观察不可用或 live loader/socket 未清空首错停批，不同新 payload 不算卸载成功。已完成项保留并准确报告 possible-partial；无精确 blueprint/unit 基线或手写 payload transfer。

证据：Charge harness 33/33、Liquid harness 37/37、Safe Stack/Unload harness 34/34，共 104/104；Batch 4B-0 50/50 与 4B-1 66/66 回归通过。全部 Scripts 使用 Caves of Qud `2.0.214.66` Managed 引用、C# 9 warnings-as-errors 编译成功，`git diff --check` pass。未启动 Caves of Qud；这些 harness 主要是源码边界断言，真实对象、事件、能量、veto、其他 mod handler、CheckStack 目标选择和 partial failure 尚未验证。

## Batch 4B-3 逐文件幂等迁移

状态：2026-07-12 实现与隔离验证完成；4B-3 harness 72/72，所有既有 4B harness 回归及全 Scripts Roslyn C# 编译通过。没有启动 Caves of Qud，不标记 bootstrap、菜单审批或 gameplay `verified`。

Legacy config：

- 迁移不再把多个 target 伪装成全局原子事务。每个 candidate 独立分析、精确备份、批准和写入；没有 global preflight、completion fast path 或 stop-after-first-file。
- 严格有效的 Local target 永远权威，legacy 损坏、未批准或备份失败也不得修改它。严格无效的 Local target 同样原字节保留，只将本文件列为 withheld；无关默认文件与 active 配置仍可初始化/写入。
- target 缺失时，缺失/known packaged source 可独立使用默认值；有效且已批准的用户 legacy 从已验证精确备份迁移。Malformed source、backup failure、target write failure、pending approval、source drift 和 target conflict 只暂停对应 target。
- v1 migration dry-run/Markdown/result/completion/approval、v1 backup manifest、Legacy Options 报告、旧 schema v2/v3 report/backup 的 hash 在故障注入前后保持不变。当前 legacy migration 的 backup 与 dry-run/Markdown/result/diagnostic completion/approval 使用独立 v2 namespace；completion marker 只用于诊断当前分析结果。

Approval evidence：

- pending fingerprint 只包含当前 `RequiresApproval && Valid && BackupVerified` 的 review-ready 集合，不把 backup-blocked candidate 混入批准。
- v2 JSON 与 Markdown 审阅证据必须都成功落盘；随后重新读取并核对 migration ID、fingerprint、来源路径、SHA、review-ready 集合和 Markdown hash 表述。只有该检查通过，UI review 才标记 ready。
- `ApprovePendingMigration` 会独立重算来源/backup/fingerprint，读回同一 JSON/Markdown，再仅把 review-ready hashes 写入 v2 approval。任一证据缺失、陈旧、重复、漂移或不可读时拒绝批准，不创建 active target；修复 backup 后必须形成新的审阅集合和 fingerprint。

Settings 与 Legacy Options：

- Hidden Legacy Options 不再是 external settings 来源或 runtime readiness gate。Options 可用后，每进程只 best-effort 读取并记录 `HookAutoget`、`AutoDisassembleAfterPickup`、`NormalizeScrapToggleKeys` 三个历史 ID；不修改 settings，不写或覆盖旧 migration report。
- Settings v1/v2→v3 从 immutable snapshot 开始，按来源版本和 SHA 建立逐字节精确 raw backup。备份 SHA 和来源 SHA 在转换/保存前重验；调用方进行纯 model 转换，最终通过正常 strict-validation、source-SHA-protected atomic writer 提交。旧 prepared/completed schema report 不再是 gate 且保持原样。

隔离证据：

| 检查 | 结果 |
|---|---|
| 已批准修改 liquids 与仍 pending buy 并行、逐文件迁移/withhold | pass |
| 有效 Local 权威；无效 Local 原字节保留且只封锁本 target | pass |
| modified ambiguous legacy + 无效 Local 组合保持 conflict 且 pending=0 | pass |
| Analyze 后有效 packaged-equivalent Local 消失会 force-withhold | pass |
| 单 candidate backup/target write/diagnostic path 故障隔离 | pass |
| approval 仅覆盖 `BackupVerified` review-ready 集合 | pass |
| v2 JSON + Markdown 必须持久化并由 approval 路径读回核对 | pass |
| canonical dry-run 不提前写入 review-ready 状态字段 | pass |
| v1 migration/backup/Legacy Options/旧 schema 证据 hash 不变 | pass |
| completion marker 仅诊断；markerless 与 stale-marker 重跑幂等 | pass |
| settings BOM/CRLF/无末尾换行精确备份、损坏 backup 停止 | pass |
| 生产源码无 global gate、stop-after-first 或 Legacy Options runtime gate | pass |
| Batch 4B-3 总计 | **72/72 pass** |

回归：Batch 4B-0 **50/50**、Batch 4B-1 **66/66**、Batch 4B-2 Charge **33/33**、Liquid/Tidy **37/37**、Safe Stack/Unload **34/34**。全 `Scripts/*.cs` Roslyn C# 编译通过。未启动游戏；实际 `DataManager.LocalPath` 生命周期、bootstrap 顺序、文件权限、玩家审批 UI、游戏动作和卸载矩阵仍为 `not verified`。

## Batch 5 Markers / Zone Trade / Journal

状态：2026-07-12 完成 5.1–5.4 静态/隔离实现；Batch 5 harness 50/50、全 Scripts 编译和 diff check 通过。没有启动 Caves of Qud，不标记 display、journal、切档、换区、merchant UI 或第三方 mod gameplay `verified`。

只读身份与 signals：

- 生产源码不再读取会惰性分配的 `GameObject.ID`；扫描使用对象引用去重，诊断/creator/note secret 只读既有 `IDIfAssigned`。
- Merchant 只认原版 `IsMerchant()`；restocks 只认 `GenericInventoryRestocker`；ritual 只认 `GivesRep`。Trainer 使用 raw property/xTag、已有 `WaterRitualRecord.faction`、base primary faction、alt behavior 与 exact skill key，不调用 `RequirePart`。
- Quest giver state、QuestStarter prerequisite 与三类 active quest step 只接受当前 game 中真实存在、未完成的 exact step；无可靠 quest ID 的 `QuestItem`/dynamic/interact target 不猜测。

Display、bootstrap 与 Zone Trade：

- Display postfix 只读一份已经发布的 settings/catalog generation，使用 thread-static `try/finally` reentrancy guard；不记录日志、不观察对象、不写 journal/config、不分配 ID，也不触发 faction/skill XML lazy load。空 skill/faction catalog 不发布。
- 新游戏通过 `XRLCore.PlayerTurn` 先确保 reactive preload，再进行可选 observation。PlayerTurn、game-load 与 zone callbacks 均有 no-throw boundary；core/settings/catalog 的重复失败按 live game 引用 + GameID 以 10 turn backoff 重试，显式 recovery 命令不受节流。
- Zone Trade 在 exact merchant identity 后才检查 phase、`WillTrade`、melee/on-fire readiness；可接受物品使用 vanilla relevance，inventory 枚举过滤 `HiddenInInventory`。

Journal 与 per-save transient：

- Important-target 自动 toggle 默认关闭，关闭时在 zone scan 前返回；开启后每 game turn 最多扫描一次，并以对象引用避免同 session 重查。Observation 不再从 display 调用。
- Note ID/text 使用 zone、blueprint、direct display name、cell 与既有 ID；只通过 vanilla `JournalAPI.AddMapNote` 写入。External index 是 best-effort：note-first/index-second 允许原版风险等价的部分完成，坏 index 不覆盖，secret-ID/text-prefix cleanup 仍是 journal 兜底。
- Important-target state/cache 与 current-location 同区去重都按 live game + vanilla GameID 重置。Location zone hook 只读一份 cached settings generation，regional toggle 成功后清 dedupe 并立即按新值更新。
- 两类清理菜单在自动 toggle 仍开启时明确提示可能重建；卸载文档要求先关闭自动 toggle，再清理 note。

隔离证据：

| 检查 | 结果 |
|---|---|
| 无惰性 ID、引用去重、可靠 merchant/restocker/ritual/trainer/quest signals | pass |
| trainer catalog preload/raw key 与 quest exact active-step 正负例 | pass |
| display reentrancy/纯读、Zone Trade identity/readiness/hidden inventory | pass |
| 默认关闭零扫描、turn/reference dedupe、GameID reset、direct-name note ID | pass |
| core/settings/catalog backoff retry、empty catalog rejection、lifecycle no-throw | pass |
| location cached snapshot、regional refresh、journal cleanup/坏 index保留 | pass |
| Batch 5 总计 | **50/50 pass** |

编译：安装 build 标签 Caves of Qud `2.0.214.66` 的全部 Managed 引用（DLL 自身 AssemblyVersion 仍显示旧元数据）、C# 9、全部 `Scripts/*.cs`、warnings-as-errors，exit 0；`git diff --check` pass。`Assembly-CSharp.dll` SHA-256 为 `e1b44f36566b03811d138c30e8e20175b6463e2f6f8c2be30069688ed8dd651d`。未启动游戏。

## Batch 6 Local Wiki / Mass Psychometry

状态：2026-07-12 完成隔离/源码边界实现；`Tools/Batch6Harness` 66/66，全部 `Scripts/*.cs` 对当前游戏 Managed 引用 C# 9 warnings-as-errors 编译通过。未启动 Caves of Qud，不标记 UI、gameplay、Sundries 或 save/uninstall `verified`。

Local Wiki disclosure：

- `Local wiki/XML access and item action` 作为总开关，`Allow full wiki/XML for unidentified items (spoiler)` 默认关闭。Action creation、command handler 和 final renderer 各自捕获/重验当前授权，不信任陈旧 action result 或伪造 command。
- Spoiler 关闭时，未鉴定 root 不显示 Local Wiki action，direct handler/panel 也被拒绝。Structured Preview 的列表、搜索 source、详情、报告/外部日志使用脱敏名与理由，不请求未鉴定 blueprint/bits/parts/XML。
- 已鉴定 root 引用的未鉴定 ammo、cell、equipped/implantee/reflected `GameObject` 独立重验，不继承 root 授权。Spoiler 开启时 root 和 nested object 的 action/title/body/preview/detail/report 显式传播 `[SPOILER]`。
- Inventory command 使用 Prefix 在原版 handler 前消费，不再新写 inventory-action bookkeeping 属性；final panel 保留不主动 `RequestInterfaceExit` 的设计。

Mass Psychometry：

- Qud Autopilot 独立 Preview/Run command 已移除。只有玩家主动使用的原版 ability command，且 owner/actor/player/settings 都匹配时才领取；否则 fail-open。
- 顺序为：visible direct inventory 预飞 `N` →首次确认→恰调用一次原版 `Psychometry.Activate(first)`→丢弃旧计划并从 live state 重新规划→只在 identity/key 集合变化时二次确认→逐项 live revalidation 和原版 recipe-state 提交。首次取消时 Activate 调用数为 0，正常未变集合只出现一次 prompt。
- 候选要求 actor-specific Psychometry action、epistemic status 2、当前 Sifrah/复杂度可学、exact `ActiveBlueprint ?? Blueprint`、exact unknown blueprint/recipe。Sample/理解/recipe 成功且提交前重验后，只写原版 learned blueprint / known recipe 集合。
- Harmony Prefix 在本功能开启时优先于 `Ceres_Sundries` 领取精确 command，关闭时不拦截后续 Sundries/原版。这仅是源码共存边界，不是实机共存证据。

隔离证据：

| 检查 | 结果 |
|---|---|
| Wiki 总开关/默认 spoiler、三层重验、Structured Preview/nested 脱敏 | pass |
| Spoiler root/nested title/body/detail/report 传播、final detail refresh/search source 边界 | pass |
| Psychometry 入口、首次 cancel、恰一次 Activate、post-gate replan/变化集再确认 | pass |
| exact candidate/recipe、sample/实时漂移、reentrancy、Sundries 优先级源码边界 | pass |
| Batch 6 总计 | **66/66 pass** |

Renderer 部分的主要证据是源码边界断言和全 Scripts 编译，不等于真实 UI 绘制证据。尚缺：modern/classic inventory/context 返回、真实 unidentified/nested object、confused/cooldown/Reality Distortion、Sundries 单独与共存、recipe 保存/重载、禁用与物理卸载后读档。

## Batch 7 Vanilla Messages / External Logger

状态：2026-07-12 完成隔离/源码边界实现；`Tools/Batch7Harness` 56/56，全部 `Scripts/*.cs` 对当前 Caves of Qud Managed 引用 C# 9 warnings-as-errors 编译通过。未启动 Caves of Qud，不标记 UI、gameplay、Workshop 共存或长时性能 `verified`。

Vanilla message filters：

- 旧 `AutopilotTerseMessages` 全局 `Player.Messages.Terse` 切换、`Physics.EnterCell` wrapper 和对当前原版无效的 `LiquidVolume.ProcessContact` patch 已删除。两个新 Options 互相独立、默认关闭，并与外部 log dedup 分离；总开关关闭或 Options 读取失败时保留 vanilla。
- Watervine Postfix 只作用于 `Physics.SkipInPassingBy(GameObject)`，且只将 ordinal exact blueprint `Watervine`、无 runtime `SeenMessage`、`IsImportant()==false`、无 `Brain` 的 routine object 改为 skip。不翻转原版已有 skip；`Gnawed Watervine`、`Clue_BloodyWatervine`/Chiliad、runtime seen、QuestItem/Storied/玩家 mark 等 important 对象与 creature/Brain 保留，任一检查异常 fail-open。
- Blocked-path transpiler 只在 `Physics.HandleEvent(ObjectEnteringCellEvent)` 中有唯一 exact “The way is blocked by ” string anchor，且后续 opcode 是 `call`/`callvirt` 并命中三参数 `AddPlayerMessage` 时替换 call operand。缺失/多义锚点、opcode 或 call 形状不匹配时记录 error 并原样返回 IL，fail-open。
- 运行窗口要求同 GameID、zone ID、player 引用、blocker 引用和 exact text。第一行显示，距离最后实际显示行不超过 3 turns 的同键重复才折叠；折叠尝试不刷新窗口。不同 object、zone/save、non-player、missing identity、collision 文本和 option reset 都不复用旧窗口。
- Blocker/mover 是 thread-static 嵌套上下文，Harmony finalizer 在正常或异常退出时恢复前一层状态。跨调用的最后 blocker/mover process cache 使用 `WeakReference`，不因降噪强持有旧存档对象。

External logger：

- `Reduce repeated log lines` 仍只处理符合资格的 exact 连续 short Info/Debug，不处理 Warn/Error/exception/force/多行/过长行。它不读取或写入 vanilla filter 状态。
- Exact duplicate 在 timestamp `FormatLine`、复合 suppression key/临时 `List`、Recent buffer、file append 和 Unity mirror 之前返回。下一不同行才按 Unity/Recent/file 可观察顺序先 flush suppression summary，再写新行。
- Logger reentrancy 使用 `[ThreadStatic]` guard，Recent/file/session/suppression 共享状态在同一 `Gate` 内串行。隔离断言另覆盖 `Clear`/`StartSession`、cross-level、reentrant call、并发 writer 和 Unity 精确写入数。

隔离证据：

| 检查 | 结果 |
|---|---|
| 两个 default-off Options、master/read failure fail-open、external dedup 独立 | pass |
| routine exact Watervine 与 variant/seen/important/Brain 负例；无 global Terse/liquid patch | pass |
| blocked-path 3-turn displayed-line window、identity/reference/text 键与负例 | pass |
| unique-call/opcode transpiler、IL fail-open、nested thread context/finalizer、weak process cache | pass |
| logger pre-format/key/List/Recent/file/Unity return、summary 顺序、session/reentrancy/concurrency | pass |
| Batch 7 总计 | **56/56 pass** |

Workshop `3395456880` 自己默认启用的 pass-by 选项会通过全局 `Terse` 隐藏整类消息；单独测试 Qud Autopilot exact-Watervine 路径前需先关闭该选项。尚缺真实 pass-by/blocked/collision/world-map UI、Workshop 单独/共存、`Player.log` patch 加载证据，以及长时日志体积、分配和帧时基线。

## Batch 8 Zone/Rest Tidy Scheduler

状态：2026-07-12 完成隔离/源码边界实现；`Tools/Batch8Harness` 59/59，全部 `Scripts/*.cs` 对当前 Caves of Qud Managed 引用以 C# 9 warnings-as-errors 手动编译通过，全部旧 harness 回归通过。未启动 Caves of Qud，不标记 gameplay 或卸载 `verified`。

用户与迁移边界：

- `Run Tidy Pack once` 手动入口继续存在且不读自动 toggle。单一 `AutoTidyAfterZoneOrRest` 设置默认 false，同时控制 zone/rest 入队与消费。
- Pickup finalization 不再引用 Tidy，生产 settings/router 不再有 `AutoTidyAfterPickup` 运行时符号。Repository 仍严格接受 v1 raw `autoTidyAfterPickup` 迁移输入，但 v1 无论旧值如何都将新 toggle 设为 false。
- Toggle 在事件入队、rest 开始/结束、PlayerTurn 消费与 request snapshot 复查；保存成功的 toggle-off 主动清 pending 和当前 rest 资格。关闭期间的事件不会在重新开启后回放。

Zone/rest 与中断：

- Zone callback 只比较 `ZoneManager.SetActiveZone(Zone)` 前后的 playable ZoneID。初次 load/setup、同 ZoneID 对象重建、world map 本身与 local→world→同 local 不触发；local ID 变化或 world→不同上一 local ID 可排队。Callback 本身不修改 inventory。
- Rest 仅识别 AutoAct `r`、`r+`、`z`，并要求该会话内玩家至少一次 `PassTurn`。正常完成或此后手动取消都会排队；普通 Wait/Wait N/Make Camp、NPC PassTurn 或会话前 PassTurn 不计入。
- `CheckHostileInterrupt=true`、两个明确 threat/hostile Interrupt overload，以及休息中玩家成功 `ProcessTakeDamage` 且正数 `Damage.Amount`，会删除 rest reason。普通/手动 Interrupt、零伤害、失败伤害事务或他人受伤不误删。独立 zone reason 在 rest 取消后仍保留。

消费与 footprint：

- Zone/rest reason 可合并成一次请求。下一 `XRLCore.PlayerTurn` 在任何 Tidy 调用前清 pending，只在 playable zone 且 `AutoAct.Setting` 空闲时尝试一次。若 AutoAct 忙、当前 zone 不 playable、settings/safety gate 拒绝或发生异常，当次被消费并跳过，之后不补跑。
- Scheduler 只保存静态进程状态，绑定 live `XRLGame` 引用 + vanilla GameID；换引用或 GameID 整体重置。它不添加 object/part/effect/ability/property/object ID，不写外部 cooldown/pending 文件。

| 隔离检查 | 结果 |
|---|---|
| playable ZoneID baseline/world/rebuild/travel、game/GameID reset | pass |
| `r`/`r+`/`z` + player PassTurn、manual cancel、Wait/NPC 负例 | pass |
| hostile/threat/positive-damage cancellation、zone/rest reason merge | pass |
| toggle queue/consume/off cleanup、non-playable/busy AutoAct no-retry | pass |
| manual/pickup/migration/process-only source boundaries | pass |
| Batch 8 总计 | **59/59 pass** |

尚缺真实 local 换区/上下楼/传送/world map/读档，三种 Rest 与手动取消，敌人/伤害/燃烧/持续伤害中断，busy AutoAct 调度顺序，真实 liquid/stack 结果、热路径开销，以及禁用/物理卸载后读档证据。

## Batch 8A Manual-bump Auto-dig

状态：2026-07-12 完成原版 auto-equip/下一次 bump 稳定回退；`Tools/Batch8AHarness` 53/53，全部 `Scripts/*.cs` 对当前 Caves of Qud Managed 引用编译通过。未启动 Caves of Qud，不标记装备、动作能量、挖掘、其他 mod 共存或卸载 `verified`。

Patch 与作用域：

- 旧 `CommandEvent` 路由无法提供可靠的具体 Move/目标上下文，已从生产 Auto-dig 路径删除。当前只 transpile `XRLCore.PlayerTurn`，并用 exact 当前 DLL 基线验证同一 `GameObject.Move` overload 必须恰有 12 个 call。
- 前 10 个 direct player-movement call 替换为堆栈等价 wrapper；最后 2 个属于 `CmdAttackNearest` 的 escape/path move，保持原 operand。method/overload 缺失、call 数/signature/opcode 漂移或 transpiler 异常时返回完整原 IL，Auto-dig assistance fail-open 为 inactive。
- Wrapper 还要求默认玩家 Move 参数和八个水平方向，并拒绝非玩家、master/feature/auto-dig/原版 `DigOnMove` 关闭、AutoAct action/attacking/active，以及 actor 已有 `Digging` 的情况。因此 AutoMove、Confused movement、AutoAct、autoexplore、`CmdAttackNearest` 和非默认系统 Move 不会触发自动装备。

资格与原版事务：

- 目标格必须没有 creature/door，并至少包含一个对玩家同时 `IsWall()`、`IsDiggable()`、`ConsiderSolidFor(actor)` 的对象。首次 bump 不调用 `OkayToDamage`；敌对墙/财产许可只在下一次实际 vanilla attack 链发生。
- 工具仅来自玩家 direct inventory，必须 valid、非 hidden、epistemic status 2，并有原版 `MeleeWeapon`、`DiggingTool`、`Drill`。资格观察调用 `Drill.IsReady(UseCharge:false, IgnoreSubject:true)`，不在预飞消耗电量；装备中、嵌套、未鉴定、缺 part 或不 ready 的对象不选。
- 第一次 bump 只调用一次 `AutoEquip(Forced:false, ForceHeld:true, Silent:false)`。一旦该原版事务开始，无论返回 true/false、抛异常，或 failure reporter、成功 Info/player message、decline Debug 抛异常，当前 `Move` 都被截断；成功所消耗的 Equip Item 动作和装备状态由原版保留，不手写槽位或自动恢复原武器。
- 第二次 bump 因原版装备/`Digging` 直接放行原 `GameObject.Move -> Combat.AttackObject -> BeginAttack -> PerformMeleeAttack/Drill`；readiness、charge、EMP、损坏、能量、HitsRequired、penetration、确认和伤害均由该唯一原版链负责。
- Contextual unequipped-tool attack spike 无法在不改变装备/对象结构的同时指定背包工具并保证完整原版攻击选择和事件链，因此结论为 `deferred`。`autoDiggingContextExperimental` 保持默认 false 且生产执行不读取；不存在 contextual token、自定义 part/effect/ability、`PathAsBurrower` patch 或手写 Drill/damage。

| 隔离检查 | 结果 |
|---|---|
| 当前 DLL 12 exact Move calls；前 10 wrapper / 后 2 `CmdAttackNearest` 原样；漂移 fail-open | pass |
| default/manual-player scope 与 AutoMove/Confused/AutoAct/autoexplore 负例 | pass |
| 相邻墙/door/creature/solid/diggable 和 direct identified ready vanilla tool 矩阵 | pass |
| 单次原版 AutoEquip；true/false/throw/reporting 异常均截断首个 Move | pass |
| 第二次 vanilla chain、无双 `OkayToDamage`、无 custom part/effect/token/restore | pass |
| Batch 8A 总计 | **53/53 pass** |

尚缺 Pickaxe/Jackhammer 的真实装备槽、不可卸/诅咒/其他 mod veto、两次 bump 能量和提示次数、墙/门/creature、敌对建筑确认、Drill 电池/EMP/损坏/HitsRequired/penetration、AutoMove/Confused/AutoAct/autoexplore 负例，以及 Workshop `3602041641` 单独/共存、禁用和物理卸载证据。

## main Mod Load Boundary

状态：目录/编译/Harmony 真实验证通过；随后发现的 Autoexplore runtime blocker 已静态修复，待二次实机验证。

- 失败现场：Qud Autopilot manifest 使用默认根目录加载，游戏编译 106 个 `.cs` 后失败。日志内 265 个错误全部来自 `Tools/**/obj`，另一次启动还证明 tracked harness `Program.cs` 会产生重复类型；`.gitignore` 不能限制游戏 loader。
- 第一轮真实证据：manifest 的 `Directories` 精确限定 `Scripts`、`XML` 后，日志确认旧 65-file compile、DLL 生成、Harmony、defined symbol、final load order、菜单/bootstrap、保存和 Tidy 全部成功；Tools 未进入编译。
- Runtime blocker：随后旧双 by-ref `CheckForAdjacent` wrapper 造成 6,188 次 `PlatformNotSupportedException` 并卡死。该方法级 patch 与两个重复入口已经删除，换成无 by-ref 的 item-event return hook。
- 当前静态证据：新增 patch 后 66 个生产脚本 warnings-as-errors 编译 exit 0；Batch 3 hotfix harness 30/30，全部旧 harness 回归通过；Commands 两个 bind 改为 self-closing XML。尚缺修复后的 66-file real load、autoexplore 100-turn 与无异常日志证据。
