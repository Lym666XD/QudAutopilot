# Qud Autopilot Milestones

更新日期：2026-07-12

当前进入安全重构期。审计发现的 P0/P1 完成前冻结新功能；旧文档中的 `[x]` 只证明曾有实现，不能继续作为当前 build 的验证证据。

## 状态语义

- `implemented`：实现存在，但不代表当前游戏 build 已验证。
- `verified`：在记录了游戏 build、mod commit、配置 snapshot 和测试存档的永久回归中通过。
- `known limitation`：限制已确认并公开，不能写成完成。
- `deferred`：主动暂缓并保持关闭/不存在。

没有当前证据的项目记为“待验证”，不得从“没有看到报错”推导为 `verified`。

## 当前基线

- 实施起点：commit `76dea33a96f890adc485ad7262b39878a403f10a`。
- 审计目标：Caves of Qud `2.0.211.50`、Unity `6000.0.77f1`。
- 完整文件 hash 和来源边界：`Docs/ValidationBaseline.zh-CN.md`。
- 2026-07-12 维护性/过度原子化复审：`Docs/MaintainabilityAudit.zh-CN.md`。
- 永久回归矩阵：`Docs/TestPlan.zh-CN.md`；安全重构前的项目当前均为 `not verified`。
- 游戏内 Test Matrix 只记录外部观察，不再自动改写本文件。

## 安全重构进度

| Batch | 状态 | 当前结果 / 完成条件 |
|---|---|---|
| Batch 0 基线与测试骨架 | `implemented`；静态编译通过 | 永久测试 ID 已建立；旧自动改写 Milestones 逻辑已移除；基线 hash 已记录。已使用游戏 2.0.211.50 Managed 引用编译全部 Scripts；未运行 gameplay 测试。 |
| Batch 0A 临时 P0 封锁 | `implemented`；静态编译通过 | 当时封锁了手写换电池、important-target note 创建和未验证 liquid transfer；空 action/空 match 规则 fail closed。Charge 与 liquid 临时封锁现已由 Batch 4 正式路径取代；important-target note 仍保持封锁。 |
| Batch 1 配置与默认规则 | `implemented`；静态编译/迁移复核通过，游戏内待验证 | 可变配置已迁到 `DataManager.LocalPath("QudAutopilot")`；严格 schema、immutable snapshot、原子写入、显式 LKG、逐字节备份和按 GameID state 已实现。当前 10 条 `ui_*` 规则及 settings 已在确认后保留到 Local；发布物品 action 模板的个人启用规则为 0。 |
| Batch 2 总开关与 patch 作用域 | `implemented`；静态编译/反射断言通过，游戏内待验证 | FeatureGate fail closed；CommandEvent 只 patch 两个最深 ref-bool overload；hostile filter 仅覆盖 autoexplore 及其嵌套 vanilla autoget；行为设置统一迁到 settings v2；迁移失败/冲突不写 active target；Protected Storage 活跃实现与 hook 已移除。 |
| Batch 3 Pickup / Autoget | `implemented`；runtime hotfix 30/30，游戏内复测待完成 | Autoget 只在 exact item-event return 边界增减 `Autoget`，每次重新服从 `CanAutoget`；已删除导致 macOS Mono/Rosetta 卡死的双 by-ref `CheckForAdjacent` wrapper。Nearby/Zone Pickup 保持单步 `OngoingAction`。 |
| Batch 4 库存事务 | `implemented`；全量编译与 40/40 历史静态/IL 断言通过，游戏内待验证 | Charge、Safe Stack、Unload 与六种 common liquid 的原版入口已建立；其后 Batch 4B-2 又删除字段回滚/进程锁和过强后置条件，当前以原版风险等价、首错停批和 `possible-partial` 报告为准。 |
| Batch 4A 交易入口/商人批量服务 | `implemented`；全量编译与 38/38 静态/反射断言通过，游戏内待验证 | D-07 默认关闭地隐藏无有效条目的交易选项且不调用 `Seen()`；D-08 默认关闭地为现代 TradeScreen 提供玩家物品的批量维修/充能。逐项提交、允许部分完成，不依赖 Workshop 库；settings v3 严格迁移与两项 Workshop 让步已接入。 |
| Batch 4B 维护性/原版风险等价简化 | 4B-0/4B-1/4B-2/4B-3 均 `implemented`；游戏内待验证 | Fresh-install/request snapshot、vendor preview、四条事务路径与逐文件迁移均已收口。4B-0 50/50、4B-1 66/66、4B-2 为 33/33 + 37/37 + 34/34、4B-3 为 72/72；全 Scripts 对当前游戏程序集 warnings-as-errors 编译通过。未启动 gameplay。 |
| Batch 5 Markers / Zone Trade | `implemented`；5.1–5.4 静态收口，游戏内待验证 | 只读路径无惰性 `GameObject.ID`；可靠 vanilla signals、纯 display、Zone Trade、PlayerTurn observation、默认关闭的 vanilla notes 与跨 GameID transient/cache 已通过 Batch 5 harness 50/50 和全 Scripts 编译。未启动 gameplay。 |
| Batch 6 Wiki / Psychometry | `implemented`；66/66 隔离/源码边界通过，游戏内待验证 | Local Wiki 总开关与默认关闭 spoiler toggle 在 action/handler/final renderer 三层重验，Structured Preview/nested objects 脱敏或显式 `[SPOILER]`；Mass Psychometry 只从玩家原版 ability 入口触发，首次确认后恰调用一次 `Activate` gate。 |
| Batch 7 日志与性能 | `implemented`；56/56 隔离/源码边界通过，游戏内待验证 | 外部 log dedup 与两个独立 default-off vanilla filter 拆开；routine `Watervine`（exact + 无 seen/important/Brain）、3-turn same-context blocked-path 和 duplicate hot path 已收口，全 Scripts 编译通过。 |
| Batch 8 Tidy | `implemented`；59/59 隔离/源码边界通过，游戏内待验证 | 保留手动按钮；一个默认关闭 toggle 控制真实 playable ZoneID 变化与经过玩家 `PassTurn` 的 `r`/`r+`/`z` 休息。威胁/hostile/成功正伤害只取消 rest reason，pending 在下一 PlayerTurn 单次消费且不重试；busy AutoAct 边界消费后直接跳过。 |
| Batch 8A Auto-dig | `implemented`；53/53 隔离/IL/源码边界通过，游戏内待验证 | 手动 bump 相邻可挖墙时，第一次只调用原版 `AutoEquip` 并截断该次 Move，下一次 bump 放行完整 vanilla 挖掘链；当前 DLL 的 12 个 exact Move call 只替换前 10 个直接玩家移动，最后 2 个 `CmdAttackNearest` 保持原版，签名/数量漂移 fail-open。contextual attack 研究结论为 `deferred`。 |
| Batch 9 卸载与 RC | `in progress`；真实加载通过，autoexplore hotfix 待复测 | `main` 已包含 Batch 0–8A，manifest 只加载 `Scripts`/`XML`；真实 compile/Harmony/menu/save 已通过。当前 66-script build 已静态修复运行时 by-ref wrapper 卡死，仍需真实 autoexplore、三类卸载矩阵与最终证据审计。 |

## 已实现但需要重新验证的能力

以下能力目前只能标记为 `implemented`：统一菜单、外部 JSON/日志、拾取和拆解规则、Trade UI 选择、Zone Trade、装弹/卸载/充能、Tidy Pack、本地 XML/Wiki、importance markers、可选 vanilla journal notes、Psychometry prompt、烹饪提示、autoexplore 辅助和手动 bump Auto-dig assistance。

它们需要按永久 ID 重新验证，尤其是：

- 发布规则模板污染已在 Batch 1 清理；当前 Local 仍保留原有 10 条个人规则，fresh-install 游戏内行为待验证。
- liquids 发布模板指纹漂移 P0 已由 Batch 4B-0 修复，并以 50/50 隔离断言覆盖无/损坏 marker、有效 Local target、用户修改/损坏 legacy、stale fingerprint 拒绝与幂等重跑；真实游戏启动仍待验证。
- Batch 4B-1 已消除稳定 settings/readiness generation 的重复解析和逐条日志的全目录初始化；同步 request 复用同代 settings/rules 与显式 `SafetyContext`，安全模式下每个 request 最多一次 hostile scan。隔离 harness 66/66 与全量静态编译通过，但路径切换、并发写日志和动作边界仍未在真实游戏中验证。
- Batch 4B-2 已删除液体字段 rollback/process lock 与事务 fault adapter；Charge/Unload 恢复手动逐项语义，Safe Stack 删除 O(n²) `SameAs` 预分组。三组新 harness 共 104/104，通过全量编译；真实 veto、事件、能量、堆叠身份和 partial failure 仍需 disposable-save 回归。
- Batch 4B-3 已把配置迁移改为逐文件幂等决策：有效 Local 永远权威；无效 Local 原字节保留且只封锁对应文件；没有 global preflight 或首错后停止其他文件；completion marker 只作诊断。旧 v1 migration、backup、Legacy Options 与 settings-schema 报告保持只读，新证据进入 `migration/v2/`。隔离 harness 72/72；未启动游戏。
- Batch 5.1 已移除生产源码中的活跃 `GameObject.ID` getter 调用点。Rule Editor、Blueprint picker、important-target scan 与 Zone Trade 使用 `HashSet<GameObject>` 引用去重；debug/creator 比对只读取 `IDIfAssigned`，避免只读操作给存档对象分配 ID。静态 harness 6/6；真实对象仍待游戏内验证。
- Batch 5.2/5.3 已建立共享的只读 vanilla signal resolver：merchant 只认 `IsMerchant()`，restocks 只认 `GenericInventoryRestocker`，ritual 只认 `GivesRep`；trainer 精确遵循现有 WaterRitualRecord/property/xTag/faction/alt-skill 链，active quest 只接受真实存在且未完成的 step。Faction/skill XML 在 Bootstrap 非 display 路径发布 game/mod-sensitive snapshot，display 未预热时 fail-closed。
- Display marker 每次顶层请求只读一份已发布 settings/signal snapshot，使用 thread-static reentrancy guard，失败路径不写日志、journal、配置或对象 ID。Zone Trade 使用相同 merchant identity，再独立检查 phase、WillTrade、melee/on-fire readiness，并与 vanilla 一样过滤 `HiddenInInventory`。
- Batch 5.4 已把自动 observation 移到最高优先级、no-throw 的 `XRLCore.PlayerTurn` 前缀；默认关闭 toggle 在任何 zone 扫描前由缓存 settings 决定。每 turn 与对象引用去重，note ID 只用既有 ID 或 zone/blueprint/direct-name/cell，外部 index 和 transient cache 按原版 GameID 切换。Catalog/settings 的初次瞬态失败以 10 turn backoff 重试，避免整局 fail-closed 或每回合重载。
- Important-target 与 current-location 两类 vanilla note 都保留手动入口、默认关闭自动 toggle 和 prefix/secret-ID cleanup。位置 note 的同区去重按 live game + GameID 隔离，zone hook 只读一份缓存 settings；regional toggle 成功后立即失效同区缓存。Batch 5 harness 当前 50/50；真实 display、journal、换区、切档和第三方 mod 仍 `not verified`。
- ambiguous legacy 只有在来源与内容寻址备份都验证成功、v2 JSON 与 Markdown 审阅证据都成功落盘并可读回核对时才可批准；批准集合只包含该次 `BackupVerified` 的 review-ready 文件。来源或审阅集合变化必须重新确认，不能借用旧批准激活新文件。
- Legacy Options 只在每进程首次可用时只读诊断历史上的三个 ID，不修改 external settings，也不再作为运行时 gate。Settings v1/v2→v3 在正常 validated atomic writer 前保存逐字节精确备份并两次核对来源 SHA；旧多阶段 schema 报告不再参与正确性判断且保持原样。
- Autoget/Pickup 的静态修复已进入 Batch 3；门、墙、飞行、其他 mod veto、敌人/用户中断和能量 trace 仍需 disposable-save 回归。自动换电池、Safe Stack、Unload 和 common-liquid transfer 已在 Batch 4 恢复执行，但原版事件、能量、veto、partial failure 与液体故障注入仍需游戏内回归。
- CommandEvent、总开关和 hostile patch 已完成静态收口，但尚未用 vanilla baseline 做游戏内验证。
- display marker 已成为纯格式化路径；important-target note 的历史临时封锁已由 5.4 架构修复解除。自动 note 仍默认关闭，启用后只写可识别、可清理的原版 map note，不写自定义 object/part/effect/system。
- Zone Trade、trainer、ritual 和 quest marker 的旧猜测信号已删除并有隔离断言；真实游戏正负例仍待验证。
- Batch 6 已用共享 disclosure snapshot 收口 Local Wiki：未鉴定且 spoiler toggle 关闭时不出现 item action，伪造 handler/direct panel 也被最终 renderer 拒绝；picker、Structured Preview 的列表/搜索/详情/外部日志及已鉴定 root 引用的未鉴定 ammo/cell/reflected object 都不再请求 `AsIfKnown=true`/blueprint/parts/XML。Toggle 开启时 UI 与报告明确标为 spoiler。
- Mass Psychometry 已删除独立 Preview/Run command 旁路，只在玩家主动激活原版能力、owner/actor/settings 全部匹配时接管。流程为预飞真实候选 `N`→首次确认→恰一次 `Psychometry.Activate(first)` 保留 confused、ability availability/cooldown 与 Reality Distortion veto→重新规划→只在 identity/key 集合变化时二次确认；纯枚举顺序变化不会多弹确认。候选使用 visible direct inventory、actor-specific vanilla action、epistemic status 2、Sifrah/complexity、exact ActiveBlueprint/recipe/known 语义；sample 成功并再次重验后才提交 vanilla learned/known recipe state。Batch 6 harness 66/66；真实 ability、UI、Sundries 共存和 recipe 存档仍 `not verified`。
- Batch 7 已删除原有全局 `Player.Messages.Terse` 切换和无效 `LiquidVolume.ProcessContact` patch。两个新 Options 独立且默认关闭：Watervine 过滤只在 `Physics.SkipInPassingBy` 对 blueprint exact `Watervine`、无 runtime `SeenMessage`、非原版 important、无 Brain 的对象返回 skip，Gnawed/Chiliad/Bloody 等变体保留，异常 fail-open；blocked-path transpiler 只替换普通地面 “The way is blocked by ...” 唯一调用。
- Blocked-path 只折叠同 GameID/zone/player/blocker/exact text 且距离最后实际显示行不超过 3 turns 的重复；不同 blocker 对象等上下文不折叠。Process-only blocker/player cache 使用弱引用，不强持有旧存档对象。IL 锚点/opcode 缺失/歧义时返回原指令 fail-open，thread-local 上下文由 Harmony finalizer 恢复。外部 log dedup 保持独立，exact duplicate 在 timestamp format、key/List 分配和 file append 前返回。Batch 7 harness 56/56、全 Scripts 编译通过；真实 UI/gameplay、Workshop 共存和长时性能仍 `not verified`。
- Batch 8 已将旧 pickup-finalization Tidy 调用与 `AutoTidyAfterPickup` 运行时符号删除；仅保留 v1 raw `autoTidyAfterPickup` 字段的严格读取/迁移边界，且旧 true 永不开启新 zone/rest toggle。手动入口不受自动开关影响。
- Zone 信号来自 `ZoneManager.SetActiveZone(Zone)` 前后的 playable ZoneID；初次装载、同 ID 重建与 world map 本身不触发，world map 返回不同本地 ID 可触发。Rest 只认 `r`/`r+`/`z`，必须在会话内观察到玩家一次 `PassTurn`；正常结束和此后手动取消都排队，敌对/威胁中断与成功正伤害会移除 rest reason。
- Zone/rest reason 可合并为一次请求。Pending 在下一 `XRLCore.PlayerTurn` 调用 Tidy 前已清除；关闭 toggle、非 playable 上下文、busy AutoAct、settings/safety gate 或异常都不会延迟重放。状态只保存在静态进程内并按 live game 引用 + vanilla GameID 切换重置，不序列化。Batch 8 harness 59/59，全 Scripts 手动 C# 9 warnings-as-errors 编译通过；所有旧 harness 同步回归通过。一次真实 zone-triggered Tidy smoke 已完成，完整 zone/rest/中断/inventory/卸载矩阵仍 `not verified`。
- Batch 8A 已删除旧 `CommandEvent` 自动挖掘死路，改在当前 DLL 已核对的 `XRLCore.PlayerTurn` IL 边界包装前 10 个直接玩家 Move call；最后 2 个 `CmdAttackNearest` call 保持原版，exact overload 或 call 数漂移时整组不替换。wrapper 还会拒绝非默认参数，因此 AutoMove、Confused、AutoAct 与 autoexplore 不命中。
- 第一次手动水平 bump 只有在相邻格无 creature/door，且存在 `IsWall` + `IsDiggable` + `ConsiderSolidFor(player)` 的墙时才考虑 direct inventory。工具必须 valid、非 hidden、已鉴定，并同时有原版 `MeleeWeapon`/`DiggingTool`/`Drill`；`Drill.IsReady(UseCharge:false, IgnoreSubject:true)` 必须通过。随后只调用原版 `AutoEquip(false, true, false)`；一旦事务开始，无论返回 true/false、抛异常或成功后的日志/玩家消息失败，当前 Move 都被截断。成功时由原版 Equip Item 消耗动作并提示再次 bump；下一次 bump 因原版装备/`Digging` 状态直接走 `GameObject.Move -> Combat.AttackObject -> BeginAttack -> PerformMeleeAttack/Drill`，不自动换回。
- 首次 bump 不预调 `OkayToDamage`，避免同一玩家输入触发两次伤害许可事件；敌对财产/墙的原版确认只在第二次 bump 的唯一 vanilla 链发生。contextual attack spike 证明无法在不改装备/对象结构的情况下安全指定背包工具并保留完整原版事务，因此保持默认关闭且生产执行不可达；没有自定义 part/effect/token。Batch 8A harness 53/53、全 Scripts 编译通过；后来的真实 smoke 未覆盖 Auto-dig，真实槽位/诅咒装备、能量、墙、Drill、确认、其他 mod 和卸载均 `not verified`。
- 2026-07-12 首次启动暴露发布布局 P0：无 `Directories` 的 manifest 令游戏递归编译 `Tools` harness 与 SDK `obj` 生成源码，产生 265 个编译错误。目录白名单修复后的真实启动已确认 `Scripts`/`XML`、65-file compile、assembly/Harmony、菜单/bootstrap、存档和一次 zone-triggered Tidy 均成功。
- 同一真实会话随后暴露另一个运行时发布阻断：针对 7 参数、前两个 target 参数为 by-ref 的 `CheckForAdjacent` Postfix（另接收 `ref __result`）在 macOS Mono/Rosetta 下进入 `ParameterInfo.GetTypeInfoCount` unsupported path，`RunSegment` 连续记录 6,188 次异常并卡死。生产源码已删除三个方法级 Autoexplore Postfix，改为一个 `GameObject.HandleEvent(AutoexploreObjectEvent)` exact item-return Postfix；不接收/修改 `__result`，有 identity/递归/异常原子边界。新增脚本令当前预期为 66 files，Batch 3 autoget harness 30/30、全 Scripts 编译通过；真实复测仍 `not verified`。
- Footprint audit 是有限 loaded-scope 扫描，不能证明完整卸载安全。

这些是已知审计结果，不得用旧的“已完成”清单覆盖。

## 已确认产品决策

- Tidy 永久保留手动按钮；一个默认关闭的 toggle 同时控制真实 zone change 与 `r`/`r+`/`z` 休息结束。运行至少一回合后手动取消也算，敌对打断清 pending。
- Auto-dig 已采用“第一次手动 bump 原版自动装备、下一次 bump 原版挖掘”的稳定回退；contextual attack 研究失败并保持关闭。任何未来 DLL call-site 漂移会 fail-open 为纯 vanilla Move，而不是继续套用不确定 IL。
- Local Wiki 增加默认关闭的未鉴定物品完整信息 toggle。
- `[quest]` 只用于当前已接任务的可靠直接关系；静态候选使用 `[quest-giver]`。
- 可变配置迁到 `DataManager.LocalPath("QudAutopilot/...")`，先 dry-run、分类和备份，ambiguous 文件等待确认。
- 临时封锁、迁移和实验都必须可独立回退；不恢复已知不安全旧实现。
- 空交易选项过滤默认关闭、异常 fail-open，不把临时空仓当作 merchant marker 语义。
- 商人批量维修/充能默认关闭，V1 只进入现代 TradeScreen；扫描根固定为玩家，堆叠充能覆盖每个单位，逐项提交并准确报告部分完成。
- 游戏对象自动化统一采用“必要资格检查 → 逐项原版事务 → 首错停批 → 准确 partial 报告”，不再实现强于原版的字段级 rollback。
- 维护性简化以当前 commit 为锚点前向小步实施；不整体 revert 之前同时包含必要安全修复的 commit。

## `known limitation`

- 当前 footprint audit 不覆盖 unloaded zones，不能代替实际卸载测试。
- 旧 no-mod `Player.log` 是历史 smoke 迹象，但没有覆盖新的永久卸载矩阵，因此不标 `verified`。
- legacy migration 不提供多文件全局原子性；每个 target 独立提交和恢复。诊断报告或 completion marker 写入失败不会否定已提交且严格有效的 Local target；无效 Local 仍会原字节保留并只暂停对应文件，必须由玩家修复或移走后再初始化。
- Auto-dig contextual attack 没有可在不修改装备/对象结构时指定背包工具并完整保留 vanilla Drill/Combat 链的安全 API，保持实验关闭；当前已实现的是两次 bump 的原版 auto-equip 回退。
- 原版 Replace Cell 本身可能在安装新 cell 失败时只拆下旧 cell 却返回成功；Qud Autopilot 按最终 socket 报告并停止，不提供强于原版的手写回滚。上游报告见 `Docs/UpstreamEnergyCellReplacementBugReport.md`。
- 原版 `CheckStack()` 也可能先增加目标 Count、随后来源销毁被 veto，形成 partial/non-conserving 结果；Qud Autopilot 逐次检测后停批并报告，但不手写回滚原版状态。
- cell 自动卸载只能无 UI 调用原版 `EnergyCellSocket.AttemptRemoveCell` 子事务：它保留 `BeforeRemoveCell`、`CommandTakeObject`、原版能量和 cell 堆叠，但不经过 Replace Cell 外层的 `BeforeReplaceCell`、`CellChangedEvent` 与 inventory-action after 事件。该边界必须在 mod 兼容测试中公开观察。
- Steam Deck 无测试环境。

## `deferred` / 取消

- Milestone 9 自动战斗：`deferred`。
- Ammo recovery：取消，避免改变平衡。
- Steam Deck 特化：取消。
- 混合液体合并：取消。
- 全 blueprint 实例化模拟：取消。

## 下一验收门

1. 在受控存档补跑 Batch 5–8A 的 journal/marker/Zone Trade、Wiki modern/classic/context、Psychometry confused/cooldown/Reality Distortion/Sundries、Watervine/blocked-path/Workshop `3395456880`、Tidy zone/rest/中断/无重放，以及 Auto-dig 两次 bump/装备/能量/Drill/确认/Workshop `3602041641` 矩阵；同时执行既有配置/库存/交易和长时性能 trace。
2. 任何游戏内验证前先检查现有 Caves of Qud 进程，并明确 disposable save、其他 mod 集合和回滚边界。
