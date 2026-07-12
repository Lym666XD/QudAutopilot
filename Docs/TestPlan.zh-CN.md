# Qud Autopilot 测试计划

更新日期：2026-07-12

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

Batch 0 冻结时重构矩阵尚未执行，因此下表所有项目的初始证据状态都是 `not verified`。当前进度以证据列及 4.16/4.17 的真实加载与 runtime hotfix 记录为准；旧 `test_matrix.json` 中的 `save_uninstall`、`trade_ui_vendor_junk` 等 ID 只作历史保留，不满足新矩阵。

## 3. 每次代码批次的基础检查

### 3.1 静态检查

1. 确认 diff 只包含本批授权范围，没有删除或覆盖用户配置。
2. 编译当前游戏 API 目标；记录命令、退出码、警告和 commit。
3. 搜索新增的 `AddPart`、`RequirePart`、effect、ability、game system、对象 blueprint 或直接存档写入。
4. 搜索受影响 patch 的签名和本体调用方；确认 Harmony 参数与当前 build 一致。
5. 对配置和事务路径检查失败分支、异常清理、首错停批和 partial 报告。只有明确保留的单文件写入才验收原子 replace/备份；游戏对象路径不默认要求强于原版的手写回滚。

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
| `fresh_install_defaults` | 在空 Local、无 completion marker 的复制目录启动；当前官方 packaged template 不得被判为用户 ambiguous 文件，不得要求 hash approval；发布模板不得包含启用的个人拾取、拆解、买卖规则。Completion marker 只能是诊断，不得成为初始化 gate。 | 修订后的 Batch 4B-0 harness 50/50 与 4B-3 harness 72/72 pass：官方指纹可逐文件初始化，marker 缺失/陈旧不会隐藏当前来源，默认创建不受无关文件阻断。实际 Caves of Qud fresh-install 启动仍 `not verified`。 |
| `config_migration_preserves_user_data` | 分别准备当前 packaged template、用户修改 legacy、有效/无效 Local target、无/损坏 completion marker、invalid JSON、单文件 backup/target/report 故障与来源漂移。有效 Local 永远优先；无效 Local 原字节保留并只封锁自身；target 缺失时才逐文件备份/迁移；一个文件失败不封锁无关模块；不移动、覆盖或删除未确认字节。Ambiguous approval 只能覆盖同时验证来源与精确备份、且已持久化 v2 JSON/Markdown 审阅证据的集合。 | Batch 4B-3 隔离 harness **72/72 pass**：覆盖 Local 权威/原字节保留、无效 Local + ambiguous legacy 组合、Analyze→Apply Local 消失竞态、逐文件故障隔离、无 global preflight/首错停批、marker 仅诊断、v1 证据不变、v2 审阅证据持久化/读回与 `BackupVerified` approval 子集。真实 bootstrap、权限和菜单审批仍 `not verified`。 |
| `master_switch_off` | 关闭总开关，逐项触发命令、Reactive Reload、探索、显示和交易 patch；另在 zone pickup 已运行后关闭总开关，并于下一动作边界确认队列停止和状态清理。结果与未加载 mod 的 vanilla baseline 一致，只允许状态/配置/卸载恢复入口。 | 静态 gate/调用点断言 pass；vanilla gameplay baseline 仍 `not verified`。 |
| `command_single_dispatch` | 对方向、autoexplore、开容器和菜单命令计数；一个命令只进入一次最深 handler，不重复扫描或执行动作。 | 反射断言 pass：仅两个最深 ref-bool overload；运行时计数仍 `not verified`。 |
| `autoget_vanilla_veto` | 覆盖 hidden、异相、`NoAutoget`、玩家刚丢下、不可拿取、fungal vision 和模拟其他 mod veto；任何 vanilla `CanAutoget=false` 都不得翻转。普通 Check、adjacent、AutogetOnly/GetAdjacentAction 三路径不得再生成 `CheckForAdjacent_Patch`、`ParameterInfo.GetTypeInfoCount` 或 RunSegment 异常循环。 | 不存在 `CanAutoget`/全局 `ShouldAutoget` 或三个 Autoexplore 决策方法 patch；新 item-event boundary harness **30/30 pass**，allow 在 fresh capability=false 时不能生成命令。修复后真实三路径/其他 mod veto 仍 `not verified`。 |
| `pickup_topology` | 覆盖同格、合法相邻、隔墙、关闭/打开门、绕路、目标消失、超重、敌人出现和用户中断；每个回调最多一个耗能动作，退出后清理状态。 | 静态编译与动作结构断言 pass；实际 topology、energy trace、敌对/用户中断及 N=100 计数仍 `not verified`。 |
| `charge_transaction` | 覆盖普通/堆叠 cell、损坏、锈蚀、EMP、socket 变化、`CanBeSlotted`/replace/remove veto、能量不足和异常。Auto Charge 每回合最多一个；手动 Run 可逐项处理候选，每项只提交一次原版 Replace Cell。以最小最终 socket、返回值、能量和事件 trace 结算；原版 partial 可保留，首错停批，不重试或手写修复。 | Batch 4B-2 Charge harness 33/33 pass：静态确认 stack `Count` 逐单位规划、手动逐项、Auto 每回合一个、普通 stale 跳过、请求级错误/原版 false/异常/最小结果失败首错停批，且没有手写 socket/cell/能量操作。真实对象、事件、能量和 partial trace 仍 `not verified`。 |
| `safe_stack_transaction` | 准备普通同类堆叠、`AllowInventoryStack` veto、`SameAs` 边界、异常和第三方 mod 监听。每个 source 最多一次原版 `CheckStack`；同一 Run 只建立一次 settings/safety snapshot，不在原版扫描前多轮 O(n²) `SameAs` 扫描。每次调用后核对必要单位守恒；异常立即停批，不手写 Count 或回滚原版 partial state。 | Batch 4B-2 已静态确认线性 blueprint bucket、无手写 `SameAs` 预分组、live-peer gate、每 source 单一 `CheckStack` call site、单位守恒/stack reduction 与 possible-partial 报告；全 Scripts 编译通过。真实 veto、异常、原版目标选择与 N 组实测仍 `not verified`。 |
| `unload_transaction` | ammo 覆盖原版 `UnloadMagazineAmmo` false/veto/异常；cell 覆盖 `AttemptRemoveCell` 的 `BeforeRemoveCell`、`CommandTakeObject`、能量和 stack。手动 Run 对快照中候选逐项提交；普通失效可跳过，原版 false/异常首错停批，已完成项保留。最终 loader/socket 结果和 cell 外层事件缺口要公开；不要求第三方 handler 后 blueprint/unit 必须与执行前精确同形。 | Batch 4B-2 合并 harness 34/34 pass：静态确认固定候选快照逐项执行、stale 跳过、单一 ammo/cell 原版调用点、无手写 payload/count transfer、false/异常/槽未空首错停批及 possible-partial 报告。真实事件、能量、equipped、同物品 ammo→cell 和异常矩阵仍 `not verified`。 |
| `journal_display_reentrancy` | 默认 note toggle 关闭时零 zone scan/零写；开启后重复查看显示名、行动、换 zone、切换 GameID、清理和重建，不得递归、重复 note、跨存档跳过或留下无法按 secret ID/prefix 清理的记录。Display 每次顶层请求只读一次已发布 snapshot，未预热时 fail-closed，不触发 faction/skill XML 懒加载。PlayerTurn/zone/game-load hook 异常不得中断原版流程。 | Batch 5 harness **50/50** 静态/纯逻辑确认 thread-static guard、cached settings/catalog、display 无日志/Observe/JournalAPI/ID、默认关闭先于扫描、turn/reference 去重、GameID session reset、direct-name note ID、no-throw hooks、core/settings/catalog 10-turn retry backoff、只保留不可安全重写的损坏外部 index；真实 note、跨存档和 1,000 次 display trace 仍 `not verified`。 |
| `zone_trade_merchant_signal` | 使用 vanilla merchant、restocker、modded merchant、Wild Water Merchant、Mehmet、watervine farmer、同伴、玩家拥有生物和普通 Commerce/WillTrade 对象；只纳入 `IsMerchant()` 正例。Identity 成立后另查 phase、WillTrade、melee/on-fire readiness；列表必须过滤 `HiddenInInventory`。 | Batch 5 harness **50/50** 静态/纯逻辑确认无 Commerce/Restocker/name/裸 WillTrade 身份猜测，使用 `Inventory.GetObjects()`、vanilla accept relevance 与 readiness gate；真实 NPC、Trade UI 和 modded merchant 仍 `not verified`。 |
| `hostile_scope` | 分别运行 autoexplore、butcher、harvest 和其他 AutoAct；忽略远敌只在真实探索上下文生效，返回值与 hostile 引用一致。 | exploration gate、ref result 和阈值纯逻辑断言 pass；实际 AutoAct 矩阵仍 `not verified`。 |
| `invalid_config_fail_closed` | 覆盖空 match、null match、缺 action、错误 action、坏 JSON、旧 schema、未知字段和越界值；受影响破坏性动作拒绝执行并指出 rule ID/原因。 | 纯逻辑/反射检查 pass；真实动作入口仍 `not verified`。 |
| `invalid_settings_profile_liquids` | 分别损坏 settings、profile、liquids；不得静默回落到更宽松默认值，允许只读诊断和恢复 last-known-good。 | schema 与 fail-closed 调用方静态检查 pass；游戏内故障注入仍 `not verified`。 |
| `liquid_transaction` | 只用 `water`、`blood`、`oil`、`honey`、`cider`、`acid` 六种纯液体；其他 ID 不进入 group、preview 或事务。调用方不预先 `Split`，每笔只有一次原版 `MixWith(... Amount, UseTempSplit:false)`。成功时核对必要 volume/composition 守恒；veto/false/异常/后置不符时首错停批并报告 `possible-partial`，不重写原版内部字段、不手写回滚、不进程锁死。 | Batch 4B-2 Liquid harness 37/37 pass：静态确认六 ID + 原版 registry definition 双重边界、一次 collection veto/一次 `MixWith`、无 caller split/snapshot/rollback/process lock、报告保留已完成项，且 Tidy 的 Safe Stack 独立运行并排除所有液体对象。真实容器、事件与 partial 矩阵仍 `not verified`。 |
| `bulk_vendor_services` | 现代 TradeScreen 分别测试背包、装备、二层可见容器、hidden/natural/植入物排除、商人侧选择、broken/rusted/too-complex、未鉴定充能、socket/capacitor、Count>1 堆叠、水恰好/不足、对象换 holder/销毁、逐项异常与界面退出。确认取消零修改；执行报告完成/跳过/失败/实际支付/可能半提交；移除 mod 后只保留原版结果。 | Batch 4A 全量编译与静态断言 pass；游戏内矩阵仍 `not verified`。 |
| `uninstall_default` | 默认设置存档：启用时保存，禁用和物理移除后依次加载、行动、换 zone、保存、重载并回访旧 zone。 | `not verified` |
| `uninstall_notes_legacy` | 测试 notes 已启用后清理的存档，以及含旧 CommandListener/旧 Dig 风险的迁移存档；移除后可读可存，notes 和意外 Dig ability 已核查。 | `not verified` |

### 4.1 Batch 1 历史文件系统证据（2026-07-11）

本节保留首次 v1 迁移的原始主机证据和路径，不改写或删除。当前迁移器不会覆盖这些报告/备份；逐文件 v2 语义和当前隔离证据见 4.10。

- 目标在 dry-run 前不存在：`Local/QudAutopilot`。
- dry-run：`Local/QudAutopilot/migration/v1/dry-run.json`。
- 原始备份：`Local/QudAutopilot/backups/legacy-import-v1/`；`shasum -a 256 -c manifest.sha256` 为 14/14 `OK`。
- active Local 中保留 5 条 pickup、3 条 disassemble、2 条 sell `ui_*` 规则；ID、enabled、action 和 blueprint 均逐项复核。
- legacy `IsEmpty` 计算字段和 autoget `safety` 字段只从 active 新格式移除；原字节仍在备份。
- 旧 test matrix 只归档到 `validation/history/`，旧日志只归档到 `logs/archive/`；combat、protected storage 和空全局 important-target state 没有 active 文件。
- 编译：使用游戏 `2.0.211.50` Managed 引用的 Roslyn 静态编译通过；反射测试覆盖严格 schema、默认 builder 和三份发布模板，全部通过。
- 尚未因此把对应项目标为 `verified`：仍需空 Local 启动、第二次迁移幂等、坏配置真实动作以及 Workshop 替换后的游戏内测试。

### 4.2 Batch 2 历史静态证据（2026-07-11）

本节保留 Batch 2 当时的真实实现与断言，不代表当前 4B-3 迁移语义。当前逐文件迁移、只读 Legacy Options 诊断和 settings v3 升级证据见 4.10；下列旧全局 preflight、Legacy Options 写入与 settings v1→v2 状态机已被后续实现取代。

- FeatureGate 的纯逻辑断言覆盖：Options 未初始化 fail closed、master off 阻止 gameplay、只有显式 recovery policy 可在 master off 运行，且仍要求 player actor。
- command router 把主菜单/状态/配置/诊断/清理列为 recovery；拾取等 gameplay 命令不属于 recovery。
- Harmony 目标反射结果只有 `CommandEvent.Send` 的两个最深 ref-bool overload；旧外层非-ref patch 类型不存在。
- hostile filter patch 要求 `AutoAct.IsAnyExploration()`；覆盖 autoexplore 及其嵌套 vanilla autoget，不覆盖独立 autoget、butcher 或 harvest。忽略判定覆盖阈值边界、追击目标和无 Brain 负例，并同时清空 hostile/verb/visibility 与返回值。
- `AutopilotProtectedStorage` 活跃类型、拾取/区域拾取 hook 和 active state path 已移除；旧文件只保留 migration/backup 语义。
- settings schema v2 接受新增 zone/rest tidy、未鉴定 wiki、autoget hook、pickup 后拆解与 scrap-key 字段；v1 升级不会把旧 pickup-tidy true 映射为新自动开关。
- legacy option migration 只把 `Options.HasOptionValue` 确认存在的 autoget hook、pickup 后拆解和 scrap-key 标准化三个历史值迁入 settings；异常或非标准布尔值不写完成标记/不修改目标，其他退役隐藏值只记录。
- legacy 文件迁移在任何 active target 写入前全局预检 schema、来源 hash、目标 hash 和逐字节内容寻址备份；错误或冲突使本轮不写 active target（诊断报告/备份除外）。确认只批准玩家刚看到的 pending-hash 指纹；phase 2 只从已验证 backup/immutable snapshot 写，并在每次写入前及完成标记前复核来源。确认快照写入后才出现的新字节只做内容寻址 backup、明确标为未应用；若该备份失败才不写完成标记。精确已有目标可作为幂等续跑点。settings v1→v2 另有精确备份、恢复报告与保存时来源 hash 检查。
- Local Wiki 自定义 inventory command 已改为在 vanilla handler 前消费；不再新写原版 inventory-action bookkeeping 属性，`Prepare uninstall` 会清理 loaded scope 内旧属性。
- Roslyn 全 Scripts 编译 exit 0、0 warning；当前反射/纯逻辑断言 83/83 pass；`git diff --check` pass。
- 已知未自动恢复的双重故障：A target 已写、后到 B 已完成内容寻址备份，但进程在 completion marker 写入前崩溃；重跑必须 fail-closed 为 conflict，人工确认 A/B，不能覆盖任一份。后续 applied-snapshot journal 如实施，应新增崩溃点故障注入测试。

这些检查不能替代关闭/重新打开总开关后的实时行为、Trade UI 已注册 handler、现代/经典 inventory 返回行为或其他 AutoAct 类型的游戏内矩阵。

### 4.3 Batch 3 静态证据（2026-07-11；2026-07-12 hotfix 更新）

- Autoget 不再 patch `GameObject.CanAutoget()`、全局 `ShouldAutoget()`，也不 patch `AutoexploreObjectEvent.Check`/`CheckForAdjacent`/`GetAdjacentAction`。单一 Harmony 目标是无 by-ref 的 `GameObject.HandleEvent(AutoexploreObjectEvent)`；只在 `__instance == E.Item` 且 actor/item 不同的 item return 后调整事件字段，不接收 `__result`。
- deny 只移除 `Autoget`，不覆盖其他 inventory command；allow 只有 fresh `CanAutoget=true` 时才可新增偏好。`PickupPlayerDropped` 只留在玩家主动确认的 Nearby/Zone 路径。
- autoget rule/modded-object 异常由局部值决策后一次性提交；false 或未捕获异常不修改事件且不向原版冒出，thread-static guard 在 finally 解锁。action-property budget 只由 item return 后的原版路径评估，不再由 mod 重复查询。
- Nearby 与 Zone Pickup 都进入同一个单步 `OngoingAction`；每个 `Continue()` 只可能调用一次原版 `TakeObject` 或一次 `TryToMove`，且移动显式 `AllowDigging:false`。
- action 不再写/清全局 `PlayerAvoid`，不再执行 `AutoAct.Action=this`；complete、interrupt、end 共用幂等 `FinalizeOnce`，部分完成传递真实 stack 数。
- `TakeObject` 事务窗口内发生同步 AutoAct 中断时延迟 finalization；原版返回、直接 holder 和同 blueprint 直接背包数量差在 finally 中先结算，避免合堆/异常后把真实部分完成报告为 0。
- 目标按引用去重；每个目标最多构造一条缓存路径，诊断预算硬限制 `PathfindCount <= InitialTargetCount`。目标移动、离开缓存路径或 topology 变化时本轮跳过，不在同一 action 无限重算。
- carry-limit 纯函数使用 `long`；max 不可用、负数、NaN/Infinity、溢出和查询异常全部 fail closed。
- autoexplore prep 使用不含 player-dropped consent 的独立入口；一旦异步 pickup action 启动，本次 `CmdAutoExplore` 立即消费，不能覆盖刚建立的 AutoAct。手动候选报告与 Zone Loot 逐项标出 `[player-dropped: explicit pickup consent]`。
- pickup 后自动拆解旧同步批量入口暂时 `safe-paused`，避免在拾取 finalization 中连锁提交多个耗能动作；手动拆解入口保留。旧 pickup 后 Tidy 已退役且保持关闭。
- 2026-07-11 的旧方法级 patch 曾通过 40/40 反射/纯逻辑断言，但其中 ref-target 结论已被真实运行否定。当前 66-script hotfix 使用游戏 Managed 引用编译 exit 0、0 warning；专用 item-event harness 30/30，`git diff --check` pass。

仍需 gameplay 证据：同格/合法相邻、墙、关闭门与开门后下一步、绕路、`PathAsBurrower`、飞行物、hidden/phase/fungal/`NoAutoget`、另一个 mod 的 capability veto、目标消失、负重边界、敌人和用户中断、总开关运行中关闭、每回调 energy trace，以及稳定 100 目标场景的路径计数。旧 65-script build 已做 smoke 启动，但当前 66-script hotfix 尚未实机复测，因此本节不把两个永久 ID 标为 `verified`。

### 4.4 Batch 4 静态证据（2026-07-11）

- 使用 Caves of Qud `2.0.211.50` Managed 引用编译全部 `Scripts/*.cs`：exit 0、0 warning。
- 新 Batch 4 harness 对编译产物 IL、源码和发布 liquid 模板执行 40/40 断言：Charge 恰有一个原版 inventory-action call site；Safe Stack 恰有一个 `CheckStack` call site；Unload 恰有一个 ammo inventory action 和一个 cell removal 子事务；liquid 恰有一个 `MixWith` 且没有 caller-side `Split`。
- Charge/AutoCharge 中没有 `SetCell`、`RemoveOne`、`RemoveFromContext` 或额外 `UseEnergy`；Safe Stack 没有直接 `StackCount`/`Obliterate`；Unload 没有 `SetAmmo`、`SetCell`、`ReceiveObject` 或额外 `CheckStack`。
- liquid 发布模板的 include/reserve 恰为六个 common ID，`excludeLiquids` 为空；`other` 不能扩大 runtime hard allowlist。Tidy Pack 的 Safe Stack 排除所有液体对象，因此 liquid step blocked 后仍独立运行和报告。
- 永久 Test Matrix 已加入 `safe_stack_transaction` 与 `unload_transaction`，当前共 26 个大小写不敏感唯一 ID；P0/P1 名称数组与 17 项 P0 分界同步。
- `git diff --check` 通过；没有启动 Caves of Qud。因此所有 runtime veto、事件、能量、第三方 mod、原版 partial failure 和故障注入结果仍为 `not verified`。

### 4.5 Batch 4A 静态证据（2026-07-12）

- 使用 Caves of Qud `2.0.211.50` 的全部 Managed 引用，以 C# 9 编译全部 56 个 `Scripts/*.cs`：exit 0、0 warning。
- 独立 Batch 4A harness 为 38/38 pass：settings v3 默认值为 `false / false / true`；v2 混入 v3 字段、v3 缺字段、未知字段或错误类型都会被严格拒绝；v2 旧值保留、invalid settings fail closed、v1 保守决策与 prepared/complete/interruption-recovery 路径均有静态断言；三个当前游戏 Harmony target 反射解析通过；28 个永久 Test ID 大小写不敏感唯一，P0 分界为 18。
- D-07 不调用 `TradeUI.GetObjects` 或 `Seen()`；只收紧原版 true，尊重 `AllowTradeWithNoInventoryEvent`，并用 `finally` 恢复精确的旧 `TradeUI.ScreenMode`。Zone Trade 也复用同一 Trade-mode eligibility scope。
- D-08 没有新增 Harmony transpiler，也不依赖 popup suppression。遍历按引用去重并限制为深度 12 / 4096 对象；hidden、natural/default body、installed cybernetics 与稀有/未知/混合液体在规划前排除。
- Batch 4A 历史实现曾在维修 preview 复制原版确定性 repair-cost 生成算法；Batch 4B-2 已改为 preview/execution 都直接调用原版 `IsRepairableBy`，允许其写 vanilla `RepairCost`/`RustedRepairCost` cache，避免版本漂移。维修提交顺序仍保持 `UseDrams → GiveDrams → sound → RepairedEvent`。
- 充能按 stack 每个单位保存 `SplitStack(1)` remainder 并逐单位继续；socketed cell 必须为单对象，避免生成失去 socket 上下文的 remainder。水不足在下一部件付款前停，异常首错停批并报告 possible partial。
- 现代 TradeScreen 使用其 screen-wide hotkey/menu bar 列表注册两个动作；两个 Trade-layer command 已登记为默认 `Shift+R` / `Shift+C`。若框架把该 menu element 交给原版选择回调，只识别我方两个唯一 ID 的窄 `HandleMenuOption` prefix 会分发它；鼠标/手柄实际可达性仍待实机验证。事务经 `APIDispatch.RunAndWaitAsync` 回到游戏线程执行，完成后重建交易列表并刷新视图；Workshop `3395418832` / `3424547553` 活跃时分别让步。
- 本轮只读取本地 v2 设置做 strict-schema 测试；文件 SHA-256 保持 `9623243cb10e3efce2f2a0d8600081934f0e720cffe4d4382e501736f484c5fe`，未提前触发真实迁移。没有启动游戏，因此价格、事件、UI、其他 mod 与 disposable-save 结果仍为 `not verified`。

### 4.6 Batch 4B 维护性复审证据（2026-07-12）

- 本次为只读审计，基线 commit `9e65136`；没有修改源码，没有启动游戏。
- C# 从安全重构起点约 19,035 行增长到 28,320 行；行数只是定位热点的线索，不是独立失败证据。
- 静态确认 P0-11：`AutopilotConfigMigration` 中 liquids 旧 SHA `ed4b...2929` 与当前 packaged file `bfb8...3f61` 不同；无 completion marker 时进入 approval 并全局封锁 defaults。
- `AutopilotAutomationSettings.Current` 在每个 getter 重进 `Load()`；`ValidEmpty` 没有任何区分调用方；display/autoget/事务热路径需要 snapshot cache 证据。
- 液体当前每笔 transfer 两次 preflight，批次约为 `1 + 2T` 次 safety scan；字段级 rollback 无法撤销已发送事件和第三方外部状态。
- Charge 存在重复 safety/settings 扫描和过度精确后置条件；Safe Stack 存在多轮 O(n²) 候选扫描；Unload 扫全背包后第一个 action 即返回。
- 原版 `Replace Cell` / `CheckStack` / `MixWith` / vendor repair/recharge 的非原子边界作为上游风险对待；Batch 4B 不手写修复它们，只首错停批和报告 partial。
- 完整审计结论与非目标见 `Docs/MaintainabilityAudit.zh-CN.md`。

Batch 4 的 40/40 与 Batch 4A 的 38/38 仍是对当时实现的真实历史证据，但不能强制 Batch 4B 保留 snapshot/rollback/精确对象同形等旧内部形状。修订后测试应验收用户可见结果、原版调用次数、停批和数据边界。

审计阶段没有提前向当前 28-ID 代码矩阵添加未注册 ID。Batch 4B-0 继续复用 `fresh_install_defaults` 和 `config_migration_preserves_user_data`，独立 50 项 harness 断言不伪装成游戏内 Test Matrix 记录。后续如需新增 `settings_snapshot_cache`、`single_safety_scan_per_request` 或 `logger_directory_init_once`，必须在同一代码提交同步注册、更新 P0/P1 分界和静态断言。

### 4.7 Batch 4B-0 历史实施证据（2026-07-12）

本节保留 4B-0 当时针对全局迁移器的真实证据。4B-3 已改写迁移决策，当前修订版 4B-0 harness 仍为 50/50；completion fast path 已由“marker 仅诊断、每次按当前文件分析”取代，当前证据见 4.10。

- `AutopilotConfigMigration` 的 liquids known-published SHA 已更新为当前发布文件 `bfb8b499...663f61`；修改后 legacy 仍需精确 pending-fingerprint 确认，没有改为运行时自动信任。
- `TryWriteValidatedJson` 在 primary 原子写成功后立即设置 `written=true`；LKG 单独 best-effort 刷新，失败记录 warning 但不反转 primary 结果。
- `Tools/Batch4B0Harness` 直接编译生产版 `AutopilotConfigMigration.cs` 和 `AutopilotConfigRepository.cs`，所有路径指向临时复制目录；真实 Local 未读写。
- Harness 50/50 pass：空 Local、四个 packaged fingerprint、发布 item rules 全为 opt-in、malformed/wrong-version/`verified=false` marker、有效 Local target 原字节保留、修改 legacy 确认与 stale fingerprint 拒绝、损坏 legacy 备份/fail-closed、completion fast path、primary 失败与 LKG 失败分界。
- Caves of Qud `2.0.211.50` Managed 引用下全部 `Scripts/*.cs` 以 C# 9 编译 exit 0、0 warning；`git diff --check` pass。
- 未启动 Caves of Qud；实际 `DataManager.LocalPath` 和 bootstrap 运行时仍 `not verified`。

### 4.8 Batch 4B-1 运行时快照与 guard 去重证据（2026-07-12）

- `Tools/Batch4B1Harness` 直接编译 settings、repository、readiness、path/log 与 `AutopilotSafetyContext` 生产源码；文件系统测试全部使用 `/tmp/qud-autopilot-4b1-*`，不读写真实 Local。
- Settings 覆盖并发 cold publish、1000 次稳定读取同引用、编辑深拷贝不泄漏、来源 SHA 冲突、保存后私有发布代、同长度/同 mtime 外部编辑的显式 reload、有效→无效负缓存和修复后新 generation。
- Repository 覆盖同一路径不同 schema kind 的 cache isolation；`ValidEmpty` 已从状态和调用方删除。Readiness 覆盖 resolved path/existence/length/mtime、稳定有效/无效 generation、显式 invalidation、路径变化、缺失后创建，以及不永久缓存临时路径/读取/validator 故障。
- Path/logger 覆盖 Local root 切换、core runtime/rules/state 一次初始化、logs/backup/migration/validation 按需、8 个并发 writer 共 800 行且只有一个 session header、recent buffer 上限、日志目录删除后重建和新 Local root 跟随。
- `AutopilotSafetyContext` 纯逻辑计数确认：feature gate 和 settings 各取一次，安全模式 Run 只调用一次 hostile scan；Preview 与 settings-disabled request 不扫描。源码形状断言确认 context 没有 ambient/thread-static storage，13 个公开/turn 边界显式 capture，Tidy、Auto Charge、liquid transaction 和 Pickup 内层复用父 context。
- Harness **66/66 pass**；Batch 4B-0 harness 仍为 50/50。全 `Scripts/*.cs` 使用 Caves of Qud `2.0.211.50` Managed 引用以 C# 9 编译 exit 0、0 warning；`git diff --check` pass。
- 没有启动 Caves of Qud；并发 logger、真实 DataManager 路径切换、OngoingAction turn 边界和 hostile scan 次数仍需游戏内/性能 trace，不能标 gameplay `verified`。这是 4B-1 当时的证据；4B-2 与 4B-3 后续已分别实施，见 4.9 与 4.10。

### 4.9 Batch 4B-2 原版风险等价事务证据（2026-07-12）

- Charge 手动 Run 遍历固定规划快照，replacement stack 的 `Count` 只作为逐候选容量；Auto Charge 显式使用 `maxVanillaActions: 1`。
- 每个尝试仅提交一次原版 Replace Cell action。普通候选失效跳过；actor/context 错误、最终检查异常、原版 false/异常或最小 socket 结果不符会停止后续候选，不重试、不拆 stack、不写 socket、不额外耗能。
- 最小结果只要求原 target/socket 仍有效、socket 中不是旧 cell、且新 cell 对 live socket 兼容；不要求第三方 handler 保持精确 blueprint、charge、Count 或 object context 形状。
- `Tools/Batch4B2ChargeHarness` **33/33 pass**；全 Scripts C# 9 warnings-as-errors 编译通过。没有启动游戏，真实 veto、事件、能量、stack identity 与 partial failure 仍 `not verified`。
- Liquid collection 只接受六种 common ID 且当前 registry definition 必须来自原版 assembly；同名 mod replacement、其他 ID、混合/稀有液体在 group/preview 前排除。每笔恰有一次显式 collection veto 和一次原版 `MixWith`，无 caller-side `Split`、字段 snapshot/restore、手写 rollback 或进程锁。
- Liquid veto/false/异常/live drift/postcondition mismatch 首错停批并保留已完成计数；Tidy 随后独立运行 Safe Stack，因为 Safe Stack 硬排除所有带 `LiquidVolume` 的对象。
- `Tools/Batch4B2LiquidHarness` **37/37 pass**。静态证据不覆盖真实 liquid handler、事件、声音或原版 partial failure，仍需 disposable save。
- Safe Stack 使用 stable ordinal blueprint bucket，不再以 `SameAs` 做 O(n²) 预分组，也不在每个 source 前重扫整个 inventory。提交前若计划 bucket 已无第二个 live safe peer则跳过；否则最终兼容目标仍由原版 `CheckStack` 选择。
- 每次原版调用后观察 direct-inventory unit total 与 stack reduction；异常、不守恒或返回/数量明显矛盾时首错停批并报告可能半提交，不直接写 Count、销毁对象或回滚。
- Unload 在执行前建立 ammo/cell 候选快照，然后逐项重验并调用一次完整原版 `UnloadMagazineAmmo` action 或一次 `EnergyCellSocket.AttemptRemoveCell` 子事务。普通 stale 跳过；false、异常、观察不可用或 live loader/socket 未清空时停止剩余批次。不同新 payload 不再误判为成功。
- Unload 不手写移动 payload、不写 loader/socket、不额外 `CheckStack`，也不要求卸载后的 blueprint/unit 与执行前精确同形；已完成项与不确定当前项通过 `possible-partial` 报告。
- `Tools/Batch4B2StackUnloadHarness` **34/34 pass**。三组 4B-2 harness 共 **104/104**；4B-0 **50/50**、4B-1 **66/66** 回归通过。全部 `Scripts/*.cs` 使用当前 Caves of Qud `2.0.214.66` Managed 引用、C# 9、warnings-as-errors 编译 exit 0；`git diff --check` pass。
- 没有启动 Caves of Qud。上述 harness 主要验证源码边界和调用形状，不替代真实 veto、能量、事件、声音、堆叠身份、第三方 handler、CheckStack 目标选择和 partial-failure gameplay 矩阵。

### 4.10 Batch 4B-3 逐文件幂等迁移证据（2026-07-12）

- Legacy config 每次按 candidate 独立分析和执行，不再有 global preflight、completion fast path 或 stop-after-first-file。严格有效的 Local target 永远权威，legacy 的损坏、未批准或备份失败不得改写它；严格无效的 Local target 也保持原字节，只把对应 target 列入 withheld。
- target 缺失时，known packaged/default 可独立初始化；用户修改 legacy 必须先建立并验证内容寻址精确备份。Malformatted source、backup failure、target write failure、pending approval、source drift 或 target conflict 只暂停该 target，前后其他文件继续处理。
- v1 dry-run/Markdown/result/completion/approval、v1 backup manifest、Legacy Options 报告与旧 settings schema report/backup 均作为历史证据只读。新 legacy migration dry-run、Markdown、result、diagnostic completion、approval 和 backup 写入独立 `migration/v2/`/v2 backup namespace；completion marker 仅用于诊断。
- Approval fingerprint 只由当前 `RequiresApproval && Valid && BackupVerified` 的 review-ready 集合产生。只有 v2 JSON 与 Markdown 都成功落盘，且来源、精确 backup、fingerprint 和两份审阅内容被读回核对后，UI 才可批准；`ApprovePendingMigration` 会再次校验并只把该集合写入 v2 approval。审阅落盘失败、集合变化或来源/backup 漂移时不得生成批准或 active target。
- Legacy Options runtime readiness gate 和写入状态机已删除。Options ready 后每进程只 best-effort 读取 `HookAutoget`、`AutoDisassembleAfterPickup`、`NormalizeScrapToggleKeys` 三个历史 ID 并记录日志，不修改 external settings 或旧报告。
- Settings v1/v2→v3 从 immutable source snapshot 开始；按版本 + SHA 建立逐字节精确 raw backup并校验，备份后重验来源 SHA，再由纯 model 转换和正常 validated atomic writer 完成保存。旧 schema prepared/complete report 不再作为 gate；备份损坏时主文件保持不变。
- `Tools/Batch4B3Harness` **72/72 pass**。覆盖一份已批准修改文件与另一份 pending 文件并行、有效/无效 Local、无效 Local + modified ambiguous legacy 必须 conflict/0 pending、Analyze 后原本有效的 packaged-equivalent Local 消失必须 force-withhold、single-candidate backup/target/diagnostic 故障、approval 子集与持久审阅、canonical dry-run 不提前写 ready 字段、v1 证据 hash 不变、markerless/marker-stale 幂等重跑、BOM/CRLF/无末尾换行的 settings 精确备份、损坏 backup 停止，以及源码中不存在旧全局 gate。
- 回归：Batch 4B-0 **50/50**、Batch 4B-1 **66/66**、Batch 4B-2 Charge **33/33**、Liquid/Tidy **37/37**、Safe Stack/Unload **34/34**。全部 `Scripts/*.cs` Roslyn C# 编译通过；未启动 Caves of Qud，因此实际 `DataManager.LocalPath`、bootstrap 顺序、菜单审批、权限故障和 gameplay 都是 `not verified`。

### 4.11 Batch 5 marker / journal / Zone Trade 静态证据（2026-07-12）

- `Tools/Batch5Harness` **50/50 pass**：覆盖生产源码无活跃 `GameObject.ID` getter、对象引用去重、可靠 merchant/restocker/ritual/trainer/quest 信号及其负例、trainer raw-key/catalog preload、真实 active quest step、纯 display reentrancy 与 Zone Trade identity/readiness。
- 5.4 断言覆盖默认关闭 toggle 在扫描前 fail-closed、每 turn/reference 去重、PlayerTurn preload→observation 顺序、settings/catalog 瞬态失败按 live game + GameID 以 10 turn backoff 重试、所有生命周期 hook no-throw、important/location transient cache 跨存档重置、location hook 单一 cached settings generation，以及 regional toggle 对同区 dedupe 的失效。
- Vanilla note 只通过 `JournalAPI.AddMapNote` 写入；ID/text 不再请求事件化 display name。清理按 Qud Autopilot secret ID 与 text prefix 删除原版 note；外部 index 损坏时不覆盖原字节，并准确报告它仍被保留。
- 全部 `Scripts/*.cs` 使用 Caves of Qud `2.0.214.66` Managed 引用、C# 9、warnings-as-errors 编译 exit 0；`git diff --check` pass。没有启动游戏，真实 journal API、1,000 次 display、切档、换区、merchant/UI 与第三方 mod 仍 `not verified`。

### 4.12 Batch 6 Local Wiki / Psychometry 隔离证据（2026-07-12）

- `Tools/Batch6Harness` **66/66 pass**：Local Wiki 覆盖总开关、默认关闭 spoiler toggle、已/未鉴定 root，以及 action 创建、handler、最终 renderer 三层重验。
- Structured Preview 的列表、搜索、详情、报告与外部日志共用 disclosure snapshot；已鉴定 root 中引用的未鉴定 ammo/cell/reflected object 独立脱敏。Toggle 开启时 root 和 nested 输出显式标注 `[SPOILER]`。
- Mass Psychometry 没有独立 Preview/Run command。隔离流程覆盖预飞 `N` 后首次确认、取消时零 Activate/零写入、确认后恰一次原版 `Psychometry.Activate`、激活后重新规划，以及只在候选 identity/key 集合变化时第二次确认。
- 候选边界覆盖 player/owner、visible direct inventory、actor-specific action、epistemic status 2、Sifrah/复杂度、exact `ActiveBlueprint ?? Blueprint`、exact learned/known recipe、sample/recipe 失败、逐项 live revalidation 和 reentrancy。提交只写原版 learned blueprint / known recipe 状态。
- Harmony 共存形状为 Qud Autopilot 在自身开关启用时优先领取原版 Psychometry command，关闭时 fail-open 让 Sundries/原版继续处理。这一项只有源码边界证据，不是 Sundries 实机共存证明。
- 没有启动 Caves of Qud。真实 modern/classic inventory/context 返回、ability/cooldown/confused、Reality Distortion、Sundries 单独/共存、recipe 存档与物理卸载后读档均为 `not verified`。

### 4.13 Batch 7 vanilla message / logger 隔离证据（2026-07-12）

- `Tools/Batch7Harness` **56/56 pass**，全部 `Scripts/*.cs` 对当前 Caves of Qud Managed 引用以 C# 9 warnings-as-errors 编译通过。没有启动游戏。
- Options 矩阵覆盖两个 vanilla filter 独立 default-off、总开关关闭时同时失效、Options 读取失败 fail-open，以及 external log dedup 开关不会联动 vanilla filters。
- Watervine 断言覆盖 `Physics.SkipInPassingBy` Postfix 只把 blueprint exact `Watervine`、无 runtime `SeenMessage`、`IsImportant()==false`、无 `Brain` 的 routine object 改为 skip，不翻转原版已有 skip。`Gnawed Watervine`、`Clue_BloodyWatervine`、runtime seen、QuestItem/Storied/玩家 mark 等 important 对象和 creature/Brain 负例都保留，检查异常 fail-open。原有全局 `Player.Messages.Terse`、`Physics.EnterCell` 和无效 `LiquidVolume.ProcessContact` patch 已从生产源码删除。
- Blocked-path 窗口覆盖第一行显示，之后仅对同 GameID/zone/player 引用/blocker 引用/exact text 且距离最后实际显示行 `<=3` turns 折叠；turn 4 再显示。不同 blocker、zone、GameID、非玩家、缺失存档身份、碰撞文本与 option off/on reset 均不借用旧窗口。
- Transpiler 只在 `Physics.HandleEvent(ObjectEnteringCellEvent)` 中找到唯一 exact “The way is blocked by ” string anchor，且其后是 `call`/`callvirt` opcode + 同签名 `AddPlayerMessage` 时替换 call operand，不改堆栈形状。锚点缺失、多义、opcode 或 call 不匹配时返回原 IL 并记录 patch error；thread-static blocker/mover 在嵌套调用和异常退出时由 Harmony finalizer 恢复。上一个 blocker/mover 窗口用 `WeakReference` 持有，不为 process-only dedup 强留旧存档对象。
- External logger 仍只折叠符合资格的 exact 连续 short Info/Debug；Warn/Error/exception/force/多行/过长行不折叠。Exact duplicate 在 timestamp `FormatLine`、composite-key/临时 `List`、Recent/file/Unity 写入前返回，下一不同行按 Unity、Recent 和 file 一致顺序先 flush summary 再写新行。`Clear`/`StartSession`、cross-level、reentrant 和并发 writer 也在隔离 harness 覆盖。
- 仍需实机：分别在两个 filter off/on 下穿过普通 Watervine 与 Gnawed/Chiliad/Bloody 变体；持续撞同/不同 blocker、换 zone/切档/碰撞/world map；检查 `Player.log` 无 transpiler 失败。Workshop `3395456880` 单独/共存时，测试 Qud Autopilot 精确 pass-by 过滤前必须关闭该 mod 默认开启的全局 pass-by 选项。另记录长时日志体积、分配/帧时与并发顺序。上述 UI/gameplay/Workshop/性能证据均为 `not verified`。

### 4.14 Batch 8 zone/rest Tidy 隔离证据（2026-07-12）

- `Tools/Batch8Harness` **59/59 pass**；全部 `Scripts/*.cs` 已使用当前 Caves of Qud Managed 引用以 C# 9 warnings-as-errors 手动编译通过，全部旧 harness 也完成回归通过。没有启动 Caves of Qud，所以本节不标 gameplay `verified`。
- Zone 状态机覆盖：首次 playable 观察/首个 live PlayerTurn 只建基线；同对象、同 ZoneID 重建、进入 world map、local→world→同 local 均不触发；local→local 及 world→与上一 local ID 不同的 zone 只排队一次。换 game 引用、换 GameID 或原对象内 GameID 改变均清 process-only state。
- Rest 状态机覆盖 exact `r`/`r+`/`z`、`r`→`r+` 同会话，以及 Wait/Wait N/ongoing/null 负例。只有会话内的玩家 `PassTurn` 会建立资格；NPC PassTurn、会话前 PassTurn 或未过一回合的取消不触发。至少一回合后的正常完成或手动取消均在下一 PlayerTurn 请求一次。
- 中断覆盖 explicit threat cancellation、`IsThreat` Interrupt、object/hostile Interrupt、`CheckHostileInterrupt=true`，以及玩家成功 `ProcessTakeDamage` 且 `Damage.Amount > 0`；普通/手动 Interrupt、non-threat object、hostile check false、零伤害、失败伤害事务和他人受伤不误删。威胁只删 rest reason，不删同时存在的独立 zone reason；zone + rest 正常合并为一次 Tidy request。
- Toggle 覆盖事件入队、rest 开始/结束和 PlayerTurn 消费三个时点。关闭时事件不入队；休息开始时关闭或休息期间/结束时关闭均不能重新开启后回放；保存成功的 toggle-off 还会主动清既有 pending。非 playable 或 busy AutoAct 消费也是一次性放弃，不会回到 local zone/等到 AutoAct 空闲后补跑。
- 源码边界确认手动入口不依赖自动 toggle，pickup/pickup-entry 不再引用 Tidy，生产 settings/router 不再暴露 `AutoTidyAfterPickup`，但 repository 仍严格验证 v1 raw `autoTidyAfterPickup` 且 v1 迁移将新 toggle 置 false。PassTurn postfix 在加锁前跳过 NPC/非 rest 流量；pending 在任何 Tidy 调用前清除；scheduler 不添加 part/effect/ability/property/object ID。
- 实机仍需：在 toggle off/on 两组下覆盖本地换区、上下楼、传送、world map 往返、读档/切档/同 zone 重建；三种 Rest 正常结束与手动取消；敌人出现、实际受伤/燃烧/持续伤害、普通 Wait/Make Camp；zone/rest 同时 pending、在入队后关开关、busy AutoAct 边界必须跳过且空闲后不补跑、settings/safety 拒绝及 Tidy partial-failure。记录每个逻辑事件的 Tidy/log 次数、背包结果、回合消耗和 `Player.log` patch 载入状态。

### 4.15 Batch 8A 手动 bump Auto-dig 隔离证据（2026-07-12）

- `Tools/Batch8AHarness` **53/53 pass**；全部 `Scripts/*.cs` 已使用当前 Caves of Qud Managed 引用编译通过。没有启动 Caves of Qud，所以本节不标 gameplay `verified`。
- 当前 DLL 的 `XRLCore.PlayerTurn` 反射/IL 基线恰有 12 个 exact `GameObject.Move(string, bool, ... int)` call。Transpiler 只把前 10 个直接玩家移动 call 替换为等签名 wrapper，最后 2 个 `CmdAttackNearest` escape/path call 保留；目标 method/overload 缺失、call 数不是 12、opcode/operand 漂移或异常时返回整份原 IL。旧 `CommandEvent` Auto-dig 路由已从生产源码删除。
- 参数/状态矩阵确认只有默认参数形状的玩家水平移动可进入 preflight。非玩家、非八方向、master/feature/auto-dig/原版 `Dig on move` 关闭、AutoAct action/attacking/active、玩家已有 `Digging`、AutoMove、Confused、AutoAct、autoexplore 与非默认 Move 参数均放行原版而不自动装备。
- 目标矩阵覆盖相邻格缺失、empty、非墙、不可挖、对玩家不 solid、creature、door 负例；只有八方向相邻格无 creature/door，且至少一个对象同时满足 `IsWall`/`IsDiggable`/`ConsiderSolidFor(actor)` 才继续。首次 preflight 不调用 `OkayToDamage`，确保敌对/财产许可只在第二次 vanilla bump 发生一次。
- 工具矩阵只接受 direct inventory 中 valid、非 hidden、epistemic status 2，且同时具备原版 `MeleeWeapon`、`DiggingTool`、`Drill` 的对象；装备中、嵌套 holder、未鉴定、invalid、缺任一 part，以及 `Drill.IsReady(UseCharge:false, IgnoreSubject:true)` 拒绝/异常均不触发。Readiness 观察不消耗 charge。
- 原版事务矩阵确认第一次 bump 只调用一次 `AutoEquip(tool, Forced:false, ForceHeld:true, Silent:false)`。一旦调用开始，true/false/throw 都截断当前 Move；failure reporter、成功后的 Info/player message、decline Debug 任一抛错也不得落回 Move。true 仅报告“bump again”，能量与装备结果由 vanilla Equip Item 保持；不手写槽位、不自动恢复原武器。
- 第二次 bump 由已装备工具/原版 `Digging` 使 wrapper 让步，完整 `GameObject.Move -> Combat.AttackObject -> BeginAttack -> PerformMeleeAttack/Drill` 保留；没有 `PathAsBurrower` patch、自定义 part/effect/ability/token 或手写 damage/charge。Contextual unequipped-tool attack spike 因无法同时指定背包工具并保留完整原版选择/事件链而正式 `deferred`；默认关闭配置不进入生产执行。
- 实机仍需：分别用 Pickaxe、Nanopneumatic Jackhammer 等合法对象覆盖普通/多手/满槽/不可卸或诅咒装备、工具被其他 mod veto/移走、AutoEquip true/false/exception、每次 bump 的能量、提示次数与装备结果；覆盖墙、门、creature、敌对建筑/财产确认、Drill readiness/电池/EMP/损坏/HitsRequired/penetration，以及第二次 bump 前改装备/移动目标。另需验证 AutoMove、Confused、AutoAct、autoexplore、`CmdAttackNearest` 负例和 Workshop `3602041641` 单独/共存/禁用；记录 `Player.log` 是否出现 fail-open 警告。

### 4.16 main 游戏加载边界（2026-07-12）

- 首次启动日志已复现失败：manifest 未声明 `Directories` 时记录 `Loading path: /`、`Compiling 106 files...`、`Failure :(`。265 个编译错误全部来自 `Tools/**/obj`：105 个 `CS8652` global-using 错误与 160 个 `CS0579` 重复 assembly attribute；前一份日志还记录 tracked harness `Program.cs` 的 `CS0101`。生产 `Scripts/` 没有出现在错误列表。
- manifest 精确声明 `Scripts`、`XML` 两个加载根，Tools 中数量会随 harness 构建变化的 tracked/ignored `.cs` 全部位于加载根之外。真实日志已确认 `Loading path: Scripts`、`Loading path: XML`、旧 65-file build `Success :)`、Harmony `Success :)`、defined symbol 和最终 load order；菜单/bootstrap、存档及一次 Tidy 也成功，故目录/编译/Harmony 边界现在 `verified`。
- 当前 hotfix 新增一个生产 patch 文件，静态枚举为 66 个 `.cs` 与两个 XML。全部 Scripts 对当前 Managed 引用 warnings-as-errors 编译 exit 0；Batch 3 autoget 30/30，加上 4B-0 50/50、4B-1 66/66、4B-2 Charge 33/33、Liquid 37/37、Stack/Unload 34/34、4B-3 72/72、Batch 5 50/50、Batch 6 66/66、Batch 7 56/56、Batch 8 59/59、Batch 8A 53/53。
- 下一次重启应编译 66 个文件，并继续要求 compile/Harmony success、无 Qud Autopilot `MODERROR`。`Commands.xml` 两个 default bind 已改成原版使用的 self-closing element；还要确认不再出现 `Unexpected EndElement for keyboardBind`。

### 4.17 Autoexplore by-ref wrapper 卡死 hotfix（2026-07-12）

- 真实失败现场：保存和 zone-triggered Tidy 完整结束后，旧 `AutoexploreObjectEvent.CheckForAdjacent_Patch1` 进入 `ParameterInfo.GetTypeInfoCount` 的 `PlatformNotSupportedException`。同一 `RunSegment` 异常共 6,188 次、约 4.3 万行，日志增至 7.09 MB；退出后的 ThreadAbort/NullReference 是结果，不是起因。
- 当前生产源码完全删除 `Check`、双 by-ref `CheckForAdjacent`、`GetAdjacentAction` 三个方法级 Postfix和 `TryEvaluateAutoexploreCommand`。逆向确认三条原版路径都按 actor event→item event→读取 `Command/AllowRetry`→原版 action-property 判断，因此新 hook 只 patch `GameObject.HandleEvent(AutoexploreObjectEvent)`，exact item return 后调整局部值，不接收或修改 `__result`。
- `Tools/Batch3AutogetHarness` **30/30 pass**：覆盖 null/actor/same-object/nested-child 负例、exact item 单次调用、成功原子提交、false/throw 不提交、异常不外逸、finally 解锁、thread-local 重入，以及源码/XML 边界。Cecil 复核编译产物 Postfix 只有 `GameObject`、`AutoexploreObjectEvent` 两个 value 参数。
- 实机通过条件：玩家重新启用 mod 后，分别触发普通 autoexplore、相邻物品选择、AutogetOnly scan/GetAdjacentAction、换区后继续探索；至少运行 100 turns。`Player.log` 不得出现 `CheckForAdjacent_Patch`、`GetTypeInfoCount`、`PlatformNotSupportedException` 或 RunSegment 重复异常，原版/规则 allow、deny、其他非-Autoget command 与 fresh `CanAutoget=false` 行为保持正确。

## 5. P1 永久回归矩阵

| 测试 ID | 最小场景与通过条件 | 当前证据 |
|---|---|---|
| `trade_prompt_availability` | 总开关/功能开关关闭与 vanilla 一致；原版 false 不扫描；有商品保留、空库存隐藏、补货立即恢复、`AllowTradeWithNoInventoryEvent` 和 player-led 保留。覆盖最终 Trader 不同于 SpeakingWith、hidden item、陈旧 Container `ScreenMode`、异常 fail-open、Workshop 单独/共存及卸载。不得调用 `Seen()` 或把空仓用于 marker。 | Batch 4A 全量编译与静态断言 pass；游戏内矩阵仍 `not verified`。 |
| `settings_single_source` | Options、外部 settings、菜单显示和实际 feature gate 一致；不存在不可操作但暗中生效的默认开关。同一 action/render request 必须使用同一 immutable settings snapshot；无文件变化时不重复 parse/deserialize/Normalize/migration-report check，显式 reload 或 snapshot SHA 变化后才整体替换。Legacy Options 不得修改 external settings 或阻断 runtime。 | Batch 4B-1 隔离 harness 66/66 覆盖私有 settings generation、深拷贝、SHA 冲突、显式 reload 与 request snapshot；4B-3 72/72 覆盖 Legacy Options 三 ID 只读诊断、无 gate，以及 settings v1/v2→v3 精确备份/SHA 重验/normal writer 边界。Options/菜单/真实动作和 bootstrap 一致性仍 `not verified`。 |
| `wiki_disclosure_boundary` | 已理解/未理解 root 分别测试普通模式和 spoiler toggle；关闭时 action、伪造 handler、direct panel、final renderer、Structured Preview 列表/搜索/详情/日志及 nested ammo/cell/reflection 都不能泄露完整 blueprint/parts/XML；开启时 root/nested 显式 `[SPOILER]`。 | Batch 6 隔离/源码边界 harness **66/66 pass**；真实物品、modern/classic UI 与其他 Wiki mod 仍 `not verified`。 |
| `psychometry_activation_gate` | 只从玩家原版 ability command 进入；覆盖预飞 `N`→首次确认→恰一次原版 Activate→重新规划→只在候选集变化时二次确认→live revalidation/原版 recipe state；另覆盖 cancel、confused、cooldown、Reality Distortion、能力不可用、空/过难/已知对象、recipe/sample 缺失、reentrancy 与 Sundries 优先级。 | Batch 6 隔离/源码边界 harness **66/66 pass**；真实 ability/RD/Sundries/save 仍 `not verified`。 |
| `marker_signal_matrix` | merchant、restocks、trainer、ritual、active quest、quest-giver 分别准备正负例；没有可靠信号时不猜测，显示路径不写对象状态，且任何 preview/scan/display 不得通过惰性 `GameObject.ID` getter 分配对象 ID。Trainer override 与 quest step key 必须 raw/exact，不 trim、不把 missing 当 unfinished。 | Batch 5 harness **50/50**：覆盖 ID、merchant/restocker/ritual、trainer preload/property/NoSell/xTag/WaterRitualRecord/faction-alt、quest giver state、真实 active step/missing/raw key 与 display/Zone Trade/observation source gates。真实对象和 gameplay 矩阵仍 `not verified`。 |
| `footprint_loaded_scope` | 检查 blueprint、递归库存、journal 前缀、当前 zone 和 loaded systems；报告明确列出 unloaded zone 等未覆盖范围。 | `not verified` |
| `protected_storage_retired` | 旧 true 状态被安全关闭，运行时不再创建新文件或 hook 行为；需要的兼容清理入口仍可用。 | 静态检查 pass：活跃实现/路径/hook 已移除，v2 不含该设置；旧存档/配置游戏内回归仍 `not verified`。 |
| `tidy_event_trigger` | 手动按钮始终存在且不受默认关闭 toggle 影响；真实 playable ZoneID 改变及至少经过玩家一次 PassTurn 的 `r`/`r+`/`z` 完成/手动取消后各最多触发一次。普通 Wait/Make Camp/读档/同 ID/world-map 本身不触发；威胁/hostile/成功正伤害删 rest reason；关闭期间、非 playable 或 busy AutoAct 消费、settings/safety 拒绝与异常不延迟补跑；切换 live game 引用或 GameID 清全部进程状态。 | Batch 8 harness **59/59 pass** 覆盖状态机/源码边界，全 Scripts 手动编译通过且旧 harness 回归通过；真实 zone/rest/Harmony 顺序/inventory/卸载仍 `not verified`。 |
| `autodig_vanilla_fallback` | 背包工具通过原版装备事务处理：第一次 bump 只装备并只耗一次动作，下一次 bump 走完整 vanilla Digging/Drill/Combat；不自动换回武器。另覆盖 12→前 10 call-site IL 边界、所有首 bump 截断分支、AutoMove/Confused/AutoAct/autoexplore 负例。 | Batch 8A harness **53/53 pass**，全 Scripts 编译通过；真实装备/能量/墙/Drill/确认/其他 mod/卸载仍 `not verified`。 |
| `autodig_context_spike` | 调查是否能在不修改对象/装备关系时指定 unequipped tool 并完整保留 readiness、charge、EMP、损坏、能量和原版攻击事件链；不能满足则保持默认关闭，且生产路径必须不可达。 | API/调用链 spike 结论为 `deferred`；生产源码没有 contextual token/执行路径，游戏内只需回归默认关闭且不接管。 |

## 6. 临时 `safe-paused` 验证

Batch 0A 的历史封锁仍要保留回归，避免后续恢复旧危险实现：

- 自动换电池不得进入旧手写 replacement；当前应进入 Batch 4 的单次原版 action，而不是继续显示固定 `safe-paused`。
- important-target note 的历史 display-path 自动写入必须继续不可达；当前正式路径只允许默认关闭 toggle 启用后的独立 PlayerTurn observation，并保留 manual scan、index 与 cleanup，不再显示固定 `safe-paused`。
- liquid 不得恢复 caller-side 预拆分、字段级 rollback 或 process lock。Batch 4B-2 已改为 `possible-partial` + 首错停批，后续回归应防止这些旧机制重新进入源码。
- enabled 但缺精确 action 或有效 match 的规则被拒绝；规则文件本身不被删除或重写。
- 真正被封锁的路径使用 `safe-paused`；已恢复的原版动作/子事务路径报告真实结果或 `possible-partial`，不得伪装为强原子成功。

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
