# Qud Autopilot 安全边界与历史决策

更新日期：2026-07-13

文档状态：**已收口的历史方案 + 当前 guardrail**。原 1100 余行逐 Batch 实施计划已经完成或被后续设计取代，不再作为活跃工作清单。当前证据见 `ValidationResults.zh-CN.md`，活跃矩阵见 `TestPlan.zh-CN.md`。

## 1. 不可妥协的边界

### 存档与卸载

- 默认不向存档写入 Qud Autopilot 自定义 object、part、effect、ability、quest、game/player system 或 blueprint。
- 不为临时动作调用 `AddPart`、`RequirePart` 或等价持久结构修改。
- 不修改 pathability、墙定义、阵营声望、NPC feeling 或角色永久能力来模拟临时自动化。
- 外部状态使用 `DataManager.LocalPath("QudAutopilot")`，跨读档状态按 vanilla `GameID` 隔离。
- 可选 vanilla journal note 默认关闭、带稳定前缀并可清理。
- 原版交易、装备、拾取、拆解、配方等结果可以正常持久化；卸载不会自动撤销这些 vanilla 结果。
- loaded-scope footprint scan 只能诊断，不能代替物理移除后的读档/保存/回访测试。

### 原版规则和事务

- 原版 capability/veto 永远优先，mod 不能把明确 false 翻成 true。
- 游戏对象事务采用“必要资格检查 → 一次原版 action/API → 最小最终状态观察 → 首错停批 → 准确 partial 报告”。
- 不对原版对象字段做强原子 rollback，不重复提交，不为失败退款式补偿。
- 配置文件的单文件原子写、精确 backup 和来源 SHA 冲突保护继续保留；它与游戏对象事务是不同边界。
- 每个 scheduler callback 最多一个耗能动作；长任务必须逐回合、可中断、可清理。

### 配置与规则

- 有效 Local target 权威；无效 Local 原字节保留并只暂停自身。
- 迁移逐文件幂等；一个文件失败不封锁无关模块。
- completion marker 只作诊断，不是全局运行 gate。
- 未知字段、坏 schema、空 match、缺 action 和未知液体 fail-closed。
- 发布模板不得包含启用的个人买卖/拾取/拆解规则。

## 2. 已解决问题摘要

详细历史留在 git 和 `MaintainabilityAudit.zh-CN.md`，这里仅保留防回归结论。

| 历史问题 | 当前结论 |
|---|---|
| 发布模板混入个人规则 | 发布 item-rule 模板保持 opt-in；fresh install 指纹已校正。 |
| Autoget 覆盖 vanilla veto | 不 patch `CanAutoget/ShouldAutoget`；fresh capability false 永远优先。 |
| 自动换电池手写事务 | 每次只委托一次原版 Replace Cell；按最终 socket 结算。 |
| Display marker / journal 递归 | display 只读；journal observation 独立、默认关闭、可清理。 |
| CommandEvent 双重拦截 | 只 patch 当前最深 command overload；custom command 单次消费。 |
| Pickup 隔墙/多动作/清理 | 单步 OngoingAction、有限 path budget、统一幂等 finalizer。 |
| Zone Trade 商人猜测过宽 | 使用可靠 vanilla merchant identity，不以 Commerce/name 猜测。 |
| hostile patch 影响其他 AutoAct | 仅 exploration context；standalone AutoAct 不受影响。 |
| 空规则 fail-open | enabled rule 必须有 exact action 和有效约束。 |
| 液体 split/rollback/process lock | 一笔一次 vanilla `MixWith`；无 caller split/字段 rollback/进程锁。 |
| liquids 发布指纹漂移 | 当前 packaged SHA 显式识别，同时保留历史 known-published 指纹。 |
| 全局迁移一错全停 | 已改逐文件幂等，Local/backup/report 故障互相隔离。 |
| Tools 被游戏编译 | manifest 只加载 `Scripts`、`XML`。 |
| Autoexplore by-ref wrapper 卡死 | 三个方法级 patch 已替换为一个无 by-ref item-event hook。 |

## 3. 已确认产品决策

### D-01 Tidy

- 永久保留手动按钮。
- 一个默认关闭的 toggle 同时控制真实 playable zone change 与 `r/r+/z` 休息结束。
- 休息至少运行一个玩家回合后，手动取消也算“休息后”。
- 威胁、hostile interrupt 或成功正伤害移除 rest reason；不在战斗后补跑。
- pickup 后 Tidy 已退役，不恢复。

### D-02 Auto-dig

- 产品路径是“第一次手动 bump 原版 AutoEquip，下一次 bump 原版挖掘”。
- 第二次 bump 原样进入 `GameObject.Move -> Combat.AttackObject` 及后续原版 Combat/Drill 链。
- 不接管 AutoMove、Confused、AutoAct、autoexplore 或 `CmdAttackNearest`。
- 不添加 Digging part/ability/effect，不自动换回武器。
- contextual unequipped-tool attack 缺少完整安全 API，保持关闭；IL 目标漂移时 fail-open 为 vanilla。

### D-03 Local Wiki

- 总开关与“允许未鉴定完整信息”分离。
- spoiler toggle 默认关闭。
- action、handler、final renderer 和 nested object 必须共享同一 disclosure 语义。

### D-04 Quest marker

- `[quest]` 只用于当前已接任务的可靠直接关系。
- 静态潜在任务 NPC 使用 `[quest-giver]`。
- trainer/restocks/merchant/ritual 只使用可靠原版信号，不按名称猜。

### D-05 配置位置和迁移

- 可变设置、规则、日志、测试记录和 backup 全部在 Local。
- ambiguous 文件必须先展示精确 fingerprint/backup，再由玩家批准。
- 旧 v1 证据只读；当前审阅证据使用 v2 namespace。

### D-06 可回滚封锁

- 临时封锁、实验和迁移必须可独立前向替换。
- 不因新方案困难而恢复已知不安全实现。
- 失败路径保留此前合法 vanilla 结果，不手写逆事务。

### D-07 交易入口

- 空交易入口过滤默认关闭、异常 fail-open。
- 不调用 `Seen()` 来判断空仓，不把临时空仓当 merchant marker。

### D-08 商人服务

- Repair/Recharge 默认关闭，只进入现代 TradeScreen。
- 扫描根固定为玩家可见 inventory/equipment。
- preview/确认/逐项原版事务/部分完成报告分离；不扫描商人侧对象。

### D-09 维护性

- 不整体 revert 同时包含必要修复的历史 commit；以小提交前向简化。
- 对象事务不追求强于 vanilla 的原子性。
- 配置一致性、vanilla veto、存档无自定义类型和用户数据保护不能以“简化”为由删除。

### D-10 简化自动拆解

- 原版 `Automatically disassemble scrap` 是自动路径总开关，原版 Took/Autoexplore/action 链保留。
- 标准 Scrap 不需要规则；非标准物品只接受 external settings exact runtime Blueprint allowlist。
- important/任务/特殊/owned/未鉴定/装备/植入/含液体或 payload/player-crafted/需确认/不可拆都是不可覆盖的硬跳过。
- 旧 bits/tier/advanced rule/Treat as Scrap 不扩大范围；旧 exact-only 规则只通过一次性、内容寻址备份后的迁移进入 allowlist。

### D-11 安全纯液体

- 不采用“所有注册液体”动态放行；使用当前 build 的固定 known-ID + 预期原版类型 policy。
- 自动范围是 18 个已知普通原版纯液体。
- `acid/lava/neutronflux/warmstatic` 硬排除；`brainbrine/cloning/convalessence/proteangunk/sunslag` 默认跳过。
- 未知、新 vanilla、mod liquid 和同名 replacement fail-closed。
- 混合液体永不进入 preview/group/transaction。
- v1 include 仅兼容读取；exclude 可关闭 safe ID，reserve 保留。socketed cell 执行跳过，松脱原版 liquid cell 仅作 target。

## 4. 当前已知限制

- Autoexplore runtime smoke 已通过，但普通/adjacent/AutogetOnly 三入口与其他 mod veto 未完整验证。
- 自动拆解和交易尚无完整实机矩阵。
- 简化拆解和 18-ID 液体策略尚无重启后的 gameplay 证据。
- 原版 Replace Cell 与 CheckStack 自身可形成 partial；mod 只观察和停止。
- cell unload 使用原版 `AttemptRemoveCell` 子事务，事件面不等同完整 Replace Cell。
- footprint audit 不覆盖 unloaded zones。
- Local 外部状态删除不应破坏存档，但会失去外部恢复/索引能力。
- Steam Deck 无测试环境。

## 5. 活跃维护项

1. 完成 Autoexplore、Disassembly、Trade 三组保留矩阵。
2. 完成三类物理移除/重装存档。
3. 完成简化拆解与 18-ID 液体策略的重启实测。
4. 消除 Auto Charge 每回合重复 rule materialization/log 调用。真实会话已观察到 3295 条重复消息被 dedup。
5. 继续 Wiki/Psychometry/markers/messages/Tidy/Auto-dig 的剩余实机组合。

## 6. 回滚锚点

- `90058f8`：简化文档前的早期基线。
- `9e65136`：维护性审计回滚锚点；只用于比较，不整体 revert。
- `98593d9`：Batch 8A Auto-dig 顶端。
- `166d4c8`：游戏 loader 根目录修复。
- `5192084`：Autoexplore by-ref runtime hotfix，当前真实 smoke 基线。

任何回滚都必须先检查目标 commit 是否会重新引入个人规则、全局迁移 gate、液体字段 rollback、旧 Digging part 或 by-ref Autoexplore wrapper。

## 7. Definition of Done

发布候选至少要求：

- 当前游戏 build 生产脚本编译、Harmony 和 XML 成功；
- TestPlan 中受影响的活跃 ID 有明确实机记录；
- 自动探索、拆解、交易不会被静态 pass 冒充 verified；
- 三类物理卸载存档可加载、行动、换区、保存、重载和重装；
- 默认设置不写自定义存档类型；
- 外部配置损坏不会放宽破坏性动作；
- 文档的当前行为、风险、默认值和未来想法互相一致；
- 未完成项明确保留，不用“基本没问题”关闭。

## 8. 不在本项目中的方向

- 自动战斗、ammo recovery、Steam Deck 特化和自动确认交易。
- 混合液体合并。
- `qudtweaker:appearance` 属于 QudTweaker。
- “低打扰 / 敌意调整”属于未来独立 mod；归档 prompt 不构成 Qud Autopilot 的实施授权。
