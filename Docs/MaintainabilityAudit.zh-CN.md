# Qud Autopilot 维护性与过度原子化审计

审计日期：2026-07-12（Australia/Brisbane）

审计基线：`refactor/safety-hardening` @ `9e65136`

审计状态：只读审计完成；Batch 4B 的前向简化已实施，Batch 5–8A 也已按独立边界完成静态/隔离实现。Batch 6/7/8/8A harness 分别为 66/66、56/56、59/59、53/53；真实游戏 UI、Workshop 共存、长时性能、save 与卸载仍待验证。

## 结论

安全重构中的 Local 外置配置、严格规则校验、总开关、原版 action/API 和卸载约束必须保留。但部分实现已从“不绕过原版、不破坏存档”扩大为“尝试证明或恢复原版事务的强原子性”，导致了真实的正确性、性能、功能和维护性问题。

不整体回滚或重写自 `0d3faf0` 至 `9e65136` 的安全重构历史。以 `9e65136` 为回滚锚点，在后续独立小提交中前向简化；每个提交都必须可独立 review、测试和回滚。

统一产品原则：

> 保留必要资格检查，调用原版事务，逐项提交，首错停批，准确报告；不提供强于原版的手写原子性、回滚或状态修复。

## 定量概览

- 安全重构起点约 19,035 行 C#；审计基线约 28,320 行，增长约 49%。
- 增长包含新功能和测试设施，不能只凭行数判定冗余。
- 主要复杂度热点：配置仓库/迁移、液体事务、Charge、Unload、Safe Stack 和 Batch 4A 商人服务。
- 保守估计可删除或合并约 2,500–4,000 行；这是规划估算，不是验收指标。

## 已确认的问题

### M-01 Fresh install 被发布模板指纹误封锁（P0）

`AutopilotConfigMigration.BuildCandidates()` 为 `Config/rules/liquids.json` 写死了旧 SHA-256 `ed4b...2929`，当前发布文件为 `bfb8...3f61`。

在没有 `migration/v1/completed.json` 的新安装中，当前官方液体模板会被分类为 `modified-or-ambiguous-user-file`；全局 preflight 因等待 hash approval 而拒绝所有默认配置初始化。现有本机 completion marker 会掩盖该问题。

验收：空 Local、无 completion marker、当前发布模板可初始化；真实用户修改文件仍保留且不被覆盖。

实施状态：Batch 4B-0 已把 liquids 官方指纹更新为 `bfb8...3f61`；复制目录 harness 50/50 已覆盖空 Local、无/损坏 marker、有效 Local target、修改/损坏 legacy、stale fingerprint 拒绝和幂等重跑。

### M-02 Settings 与 migration readiness 在热路径重复解析（P1）

审计时，`AutopilotAutomationSettings.Current` 每次访问都进入 `Load()`。即使 repository cache 命中，仍可能重复 JSON parse、settings 反序列化、Normalize 与 migration-report 检查。Display marker、autoget、充能阈值和多个 feature getter 都会走该路径。

`AutopilotConfigReadStatus.ValidEmpty` 没有任何调用方与 `Valid` 区别处理，但缓存命中时仍会为它重新 parse JSON。

验收：同一 action/render batch 使用同一 immutable settings snapshot；文件 snapshot SHA 改变或显式 reload 时才重建模型。

实施状态：Batch 4B-1 已用线程安全的私有发布代缓存完成 strict validation、反序列化与 Normalize 后的 settings model；菜单编辑只修改深拷贝，保存仍检查来源 SHA，成功后发布另一份私有 clone。Repository cache 以完整路径和 schema kind 隔离有效/无效 generation，`ValidEmpty` 已删除。Batch 4B-1 当时还缓存 migration/legacy-options readiness；4B-3 已删除 Legacy Options runtime readiness gate，逐文件迁移结果只在本次 startup/recovery 决策内发布，显式配置复核会重新分析当前文件。

### M-03 全局迁移事务不能提供宣称的全局原子性（P1）

`AutopilotConfigMigration` 使用硬编码发布 SHA、dry-run/Markdown 双报告、approval fingerprint、全候选预检、两阶段写入、post-snapshot 再捕获和全局 completion gate。但多文件写入仍可在文件之间中断，不是真正的原子事务。

目标语义改为逐文件幂等：

- 有效 Local target 永远优先，绝不覆盖。
- target 缺失时才尝试迁移对应 legacy 文件。
- 迁移前保留一份逐字节精确备份。
- 单文件失败只暂停相关模块，不封锁整个 mod。
- completion marker 只作诊断，不作全局生死开关。

实施状态：Batch 4B-3 已完成上述逐文件模型。严格有效的 Local target 是权威来源，即使 legacy 损坏、未批准或备份失败也不修改它；严格无效的 Local target 同样原字节保留，但只暂停该 target。目标缺失时，各 candidate 独立完成分类、精确备份、批准与写入；一个文件的 malformed、backup failure、target write failure 或 source drift 不阻止前后其他文件。实现中已删除 global preflight 和 stop-after-first-file，completion marker 仅保留诊断语义。

旧 `migration/v1` 报告、完成/批准文件、v1 backup manifest、Legacy Options 报告及旧 settings-schema 报告均保持只读，新 legacy migration 证据写入 `migration/v2/`。ambiguous candidate 只有在来源与内容寻址备份均验证、v2 JSON 和 Markdown 审阅证据都持久化并读回匹配时才可批准；approval 只覆盖当次 `BackupVerified` review-ready 集合。无效 Local 与 modified ambiguous legacy 同时存在时，Local conflict 优先且 pending 必须为 0；若 Analyze 后原本有效的 packaged-equivalent Local 消失，执行阶段必须 force-withhold，不能用旧分析结果创建默认。4B-3 harness 72/72 通过；未启动 Caves of Qud，因此 bootstrap、菜单审批和真实 Local 权限故障仍是 `not verified`。

### M-04 Routine write 的 primary/LKG 成功语义不一致（P1）

`TryWriteValidatedJson()` 先提交 primary，再写 last-known-good，最后才设置 `written=true`。如果 LKG 写入失败，调用方收到失败，但 primary 实际已改变。

验收：primary 原子写成功后立即返回真实提交状态；LKG 为 best-effort warning，或提供实际可达的显式恢复入口。

实施状态：Batch 4B-0 已在 primary 成功后立即设置 `written=true`；LKG 刷新和提交后 `.bak.previous` 清理失败只记录不反转提交结果的 warning。

### M-05 液体 snapshot/rollback 与进程锁过度原子化（P1）

`AutopilotLiquidTransaction` 保存并重写 `LiquidVolume`、parts/effects、Physics 和 context 的大量内部状态。该回滚无法撤销已经发送的事件、声音、伤害或第三方 handler 的外部状态，而且会随原版字段变化漂移。

审计时每笔 transfer 运行两次完整 preflight，液体批次约产生 `1 + 2T` 次 safety scan。任何 mod-provided part/effect 还可能使无关容器被排除。

目标语义：保留六种 common pure liquid、玩家直接持有、容量/密封/important/兼容性检查和一次原版 `MixWith`；false/异常/简单守恒失败时标记 `possible-partial` 并停批，不手写回滚，不进程锁死。

实施状态：Batch 4B-2 Liquid 子步已完成。`AutopilotLiquidTransaction` 不再保存/恢复字段，也没有 fault adapter 或进程锁；每笔在一次明确的 `AllowLiquidCollectionEvent` 后只调用一次 `MixWith(... Amount, UseTempSplit:false)`，随后观察必要 volume/composition。false、异常、veto、live drift 或结果不符均首错停批并报告 `possible-partial`，已完成的原版结果保留。collection 与 transaction 两层都要求六种 common ID 当前仍由原版 assembly 注册；同名 mod replacement、其他 ID、混合液体和稀有液体不进入 preview。Tidy 无论 liquid 是否 blocked 都独立运行排除所有 `LiquidVolume` 对象的 Safe Stack。静态 harness 37/37 通过，真实容器/事件仍待游戏内验证。

### M-06 Charge / Safe Stack / Unload 重复 guard 与功能退缩（P1）

- 审计时 Auto Charge 一次最多可运行三次半径 30 的敌对扫描；阈值 getter 还会重复读 settings。
- Safe Stack 做 O(n²) grouping，又在每个 source 前扫 inventory / `SameAs` / settings / safety，最后原版 `CheckStack()` 再扫一次。
- Unload 扫描全部物品，但第一个 action 后立即返回，所以当前“Unload”每次只卸一个对象。精确 blueprint/unit postcondition 不能回滚，却可能把第三方合法转换误报为失败。

目标语义：每个顶层 Run 只取一次 settings/safety snapshot；对象只重验有效性、持有关系和当前原版 action 的必要条件。Auto Charge 每回合仍最多一个；手动 Charge 和 Unload 可逐项处理全部候选，首错停批。Safe Stack 保留每次原版调用后的守恒异常检测，不手写回滚。

实施状态：Batch 4B-1 已建立 request-scoped `AutopilotSafetyContext`。Batch 4B-2 Charge 已恢复手动逐项处理，Auto Charge 每回合一个；候选重验区分普通 stale 与请求级停止，最小 socket 观察不要求 blueprint、charge、Count 或 context 精确同形，静态 harness 33/33。Safe Stack 已删除 O(n²) `SameAs` 预分组/逐 source 全背包 target scan，改为线性 blueprint bucket + live-peer gate，最终兼容性仍交给原版 `CheckStack`。Unload 先建立固定候选快照，再逐项调用完整 ammo action 或 cell removal 子事务；普通 stale 跳过，false/异常/非空结果首错停批并保留已完成项，不再建立精确 blueprint/unit 基线。Safe Stack/Unload 合并边界 harness 34/34；真实事件与 partial 行为待游戏内验证。

### M-07 Batch 4A 核心正确，只做局部瘦身（P2）

保留 preview → 确认 → game-thread execution → refresh、逐项付款/提交、首错停批、stack 全单位、稀有/未知/混合液体硬排除、遍历上限和 Workshop 让步。

可删除 preview 中对原版 `Tinkering_Repair.IsRepairableBy` 的无缓存复制实现；原版只写确定性 vanilla `RepairCost/RustedRepairCost` cache，不违反“不写自定义持久类型”。

实施状态：Batch 4B-2 的独立 vendor 小步已删除无缓存复制算法；preview 与 execution 都调用原版 `IsRepairableEvent.Check` + `Tinkering_Repair.IsRepairableBy`。这只接受原版确定性 repair-cost cache，不新增 Qud Autopilot 持久类型，也不改变逐项付款/提交语义。

## 必须保留的边界

- `DataManager.LocalPath("QudAutopilot")` 外置可变配置，不回到 mod 安装目录。
- GameID 隔离的外部状态。
- 破坏性规则的严格 schema，拒绝重复字段、空 match、缺失/未知 action 和越界值。
- 单文件同目录临时文件 + replace 写入。
- schema 升级前的一份精确原字节备份。
- settings 编辑时的来源 SHA 冲突保护。
- 无效主配置不自动激活更宽松的默认动作。
- 总开关、FeatureGate 与原版 veto。
- 稀有、未知、混合液体硬跳过。
- UI 确认等存在真实时间间隔的路径，执行前仍必须重验。
- 不向存档添加 Qud Autopilot 自定义 object、part、effect、ability 或 game system。

## Batch 4B：维护性与原版风险等价重构

Batch 4B 是一个伞形验收名称，不得压成一个大提交。

### 4B-0 Fresh-install 正确性

- 状态：`implemented`；隔离 harness 50/50，全 Scripts 编译 0 warning，真实游戏启动待验证。
- 已消除发布模板旧 SHA 导致的新安装封锁。
- 已验证空 Local、无 marker、三类无效 marker、有效 Local target、用户修改/损坏 legacy 和幂等重跑。
- primary 成功与 LKG 刷新分开报告；LKG 失败不会否定已提交的 primary。
- 未删除现有 Local、legacy、backup 或 migration report。

### 4B-1 运行时快照与 guard 去重

- 状态：`implemented`；隔离 harness 66/66 与全 Scripts 静态编译通过，真实游戏/存档动作待验证。
- Settings 按 path/SHA 发布一个私有、完整 generation；读路径复用该 model，菜单编辑使用深拷贝，来源 SHA 冲突拒写，显式 reload 可处理同长度/同 mtime 的外部编辑。
- Repository cache 以 path+kind 隔离有效/无效 generation；删除无区别调用方的 `ValidEmpty`。Migration readiness 以 resolved path+fingerprint 缓存，稳定有效/无效内容不重复 parse，临时 I/O 错误可重试。
- 每个同步顶层 action 只建立一次 settings/rules/safety context；对象级 live revalidation 保留，只在真实 turn/action 边界重新扫描 hostile。
- Core runtime/rules/state 目录按解析后的 Local root 一次初始化；logs、backup、migration、history 等专用目录在实际写入时创建。Logger 并发写串行化、session header 单次初始化；同线程递归日志才被抑制。
- 本子批没有改变存档类型或游戏对象事务语义；4B-2 与 4B-3 后续已分别实施。本节前几项仍是 4B-1 当时的历史边界，不把后续结果倒写成当时证据。

### 4B-2 原版风险等价事务

- 状态：`implemented`；Charge 33/33、Liquid/Tidy 37/37、Safe Stack/Unload 34/34，当前游戏程序集下全 Scripts C# 9 warnings-as-errors 编译通过。没有启动游戏，不标 gameplay `verified`。
- 删除 liquid snapshot/field-restore/rollback/process-lock/fault adapter，保留一次原版 `MixWith` 和 partial 报告。
- Charge 保留一次原版 Replace Cell、必要 `CanBeSlotted` 与最小 socket 后检查；删除过度精确后置条件。
- Safe Stack 使用 blueprint bucket/简单候选遍历；保留原版 `CheckStack` 和守恒异常停批。
- Unload 使用原版 ammo/cell 子事务逐项处理全部候选；删除不可回滚的精确 blueprint/unit 基线。
- Auto Charge 每回合最多一个；手动 Charge/Unload 首错停批但允许前面项保留。
- Tidy 的 Liquids 与 Safe Stack 独立报告；液体步失败不必然封锁已排除液体容器的 Safe Stack。
- 四个生产事务子步合计净删除约 700 行；测试 harness 与文档单独增加，不把删行数作为正确性证据。

### 4B-3 逐文件幂等迁移

- 状态：`implemented`；4B-3 隔离 harness 72/72，4B-0 50/50、4B-1 66/66 与 4B-2 的 33/33 + 37/37 + 34/34 回归通过；全 Scripts Roslyn C# 编译通过。未启动游戏，不标 gameplay `verified`。
- 已将全局迁移生死开关改为 per-file 结果；默认初始化和主动写入都只查询对应 target。有效 Local 权威；无效 Local 原字节保留并只封锁本文件；不存在 global preflight 或首错后停止其他文件。
- completion marker 仅作诊断。现有 v1 completion/approval/report/backup、Legacy Options report 与旧 settings schema report 均保持只读；当前 legacy migration 的 dry-run、Markdown、result、completion、approval 和 backup 使用独立 v2 namespace。
- ambiguous approval 只绑定来源和内容寻址备份都验证成功的 `BackupVerified` review-ready 集合。v2 JSON 与 Markdown 必须都成功落盘并被 `ApprovePendingMigration` 重新读回核对；任何集合、fingerprint、来源或 backup 漂移都会拒绝批准并要求新审阅。
- settings v1/v2→v3 已压缩为“immutable snapshot → 精确原字节备份 → 纯 model 转换 → 来源 SHA 重验 → 正常 validated atomic writer”。旧 prepared/complete 报告不再参与 gate，且不被改写。
- Legacy Options migration 的 gate/状态机已删除；只在每进程 Options 首次可用后 best-effort 读取并记录 `HookAutoget`、`AutoDisassembleAfterPickup`、`NormalizeScrapToggleKeys` 三个历史 ID，不修改 external settings 或旧报告。
- 未来只有字段重命名、删除或语义变更才提升 schema major version；单纯新增默认关闭的 opt-in 字段不再自动建立多阶段状态机。

### Batch 7 日志热路径与精确过滤

- 状态：`implemented`；Batch 7 harness 56/56、全 Scripts C# 9 warnings-as-errors 编译通过。未启动游戏，不把隔离计数当作真实帧时/内存/日志体积证据。
- 删除了影响范围大且异常恢复不完整的全局 `Terse` wrapper，以及对当前本体不生效的 liquid patch。代替它们的是两个独立 default-off 开关和两个精确产生点：`SkipInPassingBy` 的 routine Watervine 单对象决策，以及普通地面 blocked-path 唯一 message call。
- Watervine 除 exact blueprint 外，还要求无 runtime `SeenMessage`、原版 `IsImportant()==false`、无 `Brain`；异常 fail-open。Blocked-path 用 GameID/zone/player/blocker/text 和从最后显示行起算的 3-turn 窗口，对象引用在 process-only cache 中使用 `WeakReference`，避免为降噪强持有旧存档对象。IL 失配原样 fail-open，thread context 用 finalizer 恢复。
- External logger 不再为 exact duplicate 先构造复合 suppression key。连续同 level/message 在 timestamp formatting、临时 `List`、Recent/file/Unity 前增计数并返回；只在后续不同行需要可观察 summary 时做这些工作。`[ThreadStatic]` 只防同线程递归，共享状态仍由单一 `Gate` 保护，没有为少分配牺牲并发顺序。

### Batch 8 Tidy 调度前向收口

- 状态：`implemented`；Batch 8 harness 59/59、全 Scripts C# 9 warnings-as-errors 编译与所有旧 harness 回归通过。没有启动游戏，不把状态机断言当作 gameplay/性能证据。
- 删除 pickup-finalization Tidy 调用与 `AutoTidyAfterPickup` 运行时别名，不再每个 pickup 批次启动 Liquids + Safe Stack。手动入口保持独立，仅新增一个默认关闭的 zone/rest toggle；v1 raw pickup 字段只作迁移输入且不开启新设置。
- Zone 只在真实 playable ZoneID 变化时排队，Rest 只在 `r`/`r+`/`z` 会话内玩家真实 `PassTurn` 后排队。对全局高频 `GameObject.PassTurn` postfix 先在 lock 外过滤 NPC 和非 rest 流量，避免将调度锁加到所有对象回合上。
- 中断没有将所有无参 `AutoAct.Interrupt()` 粗暴归类为威胁；只监听明确 hostile/threat 路径和成功正伤害，从而保留“运行一回合后手动取消也算休息后”的产品语义。
- Pending 为小型 process-only 状态机，按 live game 引用 + GameID 重置。PlayerTurn 在任何 Tidy 调用前清 pending；非 playable、busy AutoAct、settings/safety gate 或异常都一次性跳过，不需要 cooldown、retry queue、外部 state 或持久对象。

### Batch 8A Auto-dig 原版事务回退

- 状态：`implemented`；Batch 8A harness 53/53、全 Scripts 对当前游戏程序集编译通过。没有启动游戏，不把 IL/source 断言当作真实装备、能量、Drill、其他 mod 或卸载证据。
- 删除了缺少具体 Move/target 上下文的旧 `CommandEvent` 死路，没有再堆叠 command listener、pending token 或跨回合状态机。当前只在 `XRLCore.PlayerTurn` 的直接玩家移动 call-site 上做等签名 wrapper：当前 DLL 必须恰有 12 个 exact call，只改前 10 个，最后 2 个 `CmdAttackNearest` 原样；任何签名/数量漂移都返回整组原 IL。
- 资格层保持窄而可维护：默认参数手动水平 Move、玩家/feature/AutoAct 状态、相邻无 creature/door 的 solid diggable wall，以及 direct inventory 内 valid/nonhidden/identified、同时具有原版 `MeleeWeapon`/`DiggingTool`/`Drill` 且 ready 的工具。不复制墙伤害许可、Drill 电池/EMP/损坏/penetration 或装备槽算法。
- 第一次 bump 只委托一次原版 `AutoEquip(false, true, false)`。事务开始后所有 true/false/异常及报告/UI 异常都截断当前 Move，避免一个输入中晚期 veto 后又攻击；成功的 Equip Item 能量与可能的 vanilla partial equipment state 均按本体真实结果保留，不实现 rollback。第二次 bump 完全让原版 `Move -> Combat -> Drill` 负责，也不自动恢复武器。
- Contextual unequipped-tool attack spike 证明无法同时做到“指定背包工具”和“完整保留原版装备选择/事件链”；继续实现只会引入 thread-static token、攻击选择 patch 或手写 Drill 语义，因此明确 `deferred`。生产路径不读取默认关闭的实验字段，不添加 custom part/effect/ability、`PathAsBurrower` 或序列化状态。
- 该实现的版本敏感点只有一个可观测 IL 基线；它以 fail-open 和 53 项回归管理，而不是用宽松 pattern 猜测新 build 的 call-site。升级游戏后必须先重跑反射/IL harness，再进行实际 Move/AutoEquip 回归。

## 非目标

- 不回到 mod 安装目录作为可变配置源。
- 不放宽空 match、未知 action、损坏 JSON 或越界值。
- 不为了减行数而把 UI 确认前后的必要重验删掉。
- 不恢复旧手写 `SetCell` / `SetAmmo` / caller-side liquid `Split` / direct stack Count 路径。
- 不把新静态断言绑定为必须保留某一内部实现形状；测试应验收用户可见语义、原版调用次数和状态边界。

## 建议验收顺序

1. M-01/M-04 已在 Batch 4B-0 完成；M-02/request snapshot 已在 4B-1 完成；liquid、Charge、Safe Stack、Unload 已在 4B-2 完成静态验证；M-03 已在 4B-3 完成隔离验证。
2. Batch 5 marker/Zone Trade/observation/journal、Batch 6 Wiki/Psychometry、Batch 7 精确消息/外部 logger、Batch 8 zone/rest Tidy 和 Batch 8A manual-bump Auto-dig 均已完成静态收口。
3. 按 `TestPlan.zh-CN.md` 运行 config migration、settings/request snapshot、Batch 5–8A disposable-save、Sundries/Workshop `3395456880` 与 Auto-dig Workshop `3602041641` 共存、长时性能及卸载矩阵；静态 harness 不替代 gameplay 证据。
