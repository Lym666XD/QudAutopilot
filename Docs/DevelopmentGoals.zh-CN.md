# Qud Autopilot 开发目标

更新日期：2026-07-12

目标：做一个自动化 + quality-of-life mod，把常用微操集中到统一菜单和外部规则里，同时尽量保持存档可卸载。

## 不变原则

1. 默认不写入我们的自定义持久化类型。
   - 不默认给玩家、物品、NPC、区域对象添加 Qud Autopilot 自定义 `part` / `effect`。
   - 不默认创建会进入世界或库存的自定义 object blueprint。
   - 不默认注册会序列化进存档的自定义 game/player system。

2. 规则和状态优先放到存档外。
   - 高级规则：`DataManager.LocalPath("QudAutopilot/rules/*.json")`。
   - 菜单设置和按 GameID 隔离的外部状态：`Local/QudAutopilot/state/`。
   - 测试记录与调试输出：`Local/QudAutopilot/validation/`、`logs/`。

3. 自动化必须可预览、可解释、可中断。
   - 买入/卖出只选择 Trade UI 条目，不自动确认 `Offer`；独立商人服务必须先 preview，并保留自己的确认与部分完成报告。
   - 批量操作前后写摘要日志。
   - 安全模式下遇到敌人或危险状态应停止。

4. 功能不稳定时先安全暂停。
   - auto-dig 的旧临时 `Digging` part 方案已删除；当前只在第一次手动 bump 使用原版 `AutoEquip`，第二次 bump 由 vanilla 完成挖掘。无法安全保留完整原版链的 contextual attack 仍暂停。
   - ammo recovery 已取消，因为影响平衡。

5. 游戏对象事务优先原版风险等价，不伪造强原子性。
   - 执行前只做必要资格检查，逐项调用原版 action/API。
   - false、异常或状态不符时首错停批，准确报告 `possible-partial`，不以内部字段恢复伪造强于原版的 rollback。
   - 配置文件的单文件原子写仍保留；它与游戏对象事务是两个不同边界。

## 当前功能状态

| 模块 | 状态 | 说明 |
|---|---|---|
| 入口/菜单 | 已完成 | `QudAutopilot_OpenMenu` 统一入口，大部分功能不再占 keybind。 |
| 日志/原版消息/调试 | Batch 7 `implemented`；56/56 隔离证据，游戏内待验证 | 外部 log dedup 与 vanilla filtering 独立；routine Watervine（exact blueprint + 无 seen/important/Brain）和同上下文 3-turn blocked-path 开关默认关闭。重复外部日志在 format/key/List/file 前返回；全局 Terse 与无效 liquid patch 已删除。 |
| 安全/卸载 | `implemented`，待完整卸载矩阵 | loaded-scope footprint audit、prepare uninstall、无自定义存档类型原则；不能替代物理移除 mod 后的读档测试。 |
| 规则系统 | 已完成，需要降复杂度 | 高级 JSON + 简化白名单 + profile；玩家可配置但菜单仍偏复杂。 |
| 配置/迁移维护性 | Batch 4B 全部 `implemented`；游戏内待验证 | Fresh-install、primary/LKG、settings snapshot/cache 与逐文件幂等迁移已收口。有效 Local 权威；无效 Local 原字节保留并只封锁本文件；v1 证据只读、新证据写入 v2 namespace。Legacy Options 三 ID 只读诊断且无 runtime gate；settings v1/v2→v3 采用精确备份、来源 SHA 重验和正常 validated atomic writer。4B-3 隔离 harness 72/72。 |
| 自动拾取 | `implemented`；运行时卡死 hotfix 30/30，实机复测待完成 | Autoget 服从 fresh vanilla capability veto；原三个方法级 patch 已合并为一个无 by-ref 的 item-event return hook。附近/区域拾取已单步化并限制 topology/path budget；墙门、能量、中断及修复后 autoexplore 仍待游戏内验证。 |
| 自动拆解 | `implemented`，需要继续实测 | 手动预览/执行、最高 bit tier、玩家制作物保护、scrap key 归一保留；pickup 后同步批量触发因动作预算暂时 `safe-paused`。 |
| 自动交易/商人服务 | `implemented`，Batch 4A 静态验证通过、游戏内待验证 | Trade UI 选择卖出/买入、Zone Trade 安全浏览且不自动确认 `Offer`；可选空交易入口过滤与现代 TradeScreen 批量维修/充能默认关闭，按原版链逐项提交。 |
| 装备维护 | `implemented`；4B-2 Charge/Unload 完成，游戏内待验证 | reload 保留；Charge 手动逐项、Auto 每回合一个，采用最小 socket 观察和首错停批。Unload 固定候选快照后逐项调用原版 ammo/cell 事务，普通 stale 跳过，失败保留此前结果并报告 partial。 |
| 液体/Tidy Pack | Batch 8 `implemented`；59/59 隔离证据，游戏内待验证 | 只处理当前由原版注册的六种 common 纯液体；每笔一次 `MixWith`，Safe Stack 独立报告。手动按钮保留；单一默认关闭 toggle 已接入真实 playable zone 变化与经过玩家 `PassTurn` 的 `r`/`r+`/`z` 休息，威胁中断不补跑；消费时 AutoAct 忙也一次性跳过。 |
| 本地信息/Wiki | Batch 6 `implemented`，游戏内待验证 | 总开关 + 默认关闭 spoiler toggle；共享 disclosure gate 覆盖 action、handler、final renderer、Structured Preview 与 nested object，脱敏或显式 `[SPOILER]`；item action 不新增持久属性。 |
| Importance markers | Batch 5 `implemented`，游戏内待验证 | 纯 display 使用共享可靠 vanilla signals；merchant/restocks/ritual/trainer/active quest/quest-giver 已去除名称与宽泛 part 猜测。 |
| Journal note | Batch 5 `implemented`；默认关闭，游戏内待验证 | important-target observation 已移出 display；两类 vanilla note 都有自动 toggle、手动入口、跨 GameID transient reset 与 prefix cleanup。 |
| Psychometry/烹饪 | Batch 6 `implemented`，游戏内待验证 | 烹饪提示保留；Psychometry 仅从原版 ability 入口触发，按“预飞 N→首次确认→恰一次 Activate→重新规划→集合变化才二次确认→live revalidation/vanilla recipe state”处理，无独立菜单旁路。 |
| 自动探索 | runtime hotfix 30/30；66-script 实机复测待完成 | 旧双 by-ref wrapper 已替换为单一 item-event return hook；远敌过滤覆盖 autoexplore 及其嵌套 autoget，不覆盖 standalone AutoAct。普通/相邻/AutogetOnly 三路径、停止原因与准备流程待回归。 |
| 自动挖掘 | Batch 8A `implemented`；53/53 隔离/IL/源码边界证据，游戏内待验证 | 仅处理玩家手动 bump：direct inventory 中合格的已鉴定原版 Drill tool 在第一次 bump 通过原版 `AutoEquip` 装备并截断 Move，下一次 bump 走完整 vanilla Digging/Drill/Combat；不自动换回。AutoMove/Confused/AutoAct/autoexplore 和 contextual attack 均不接管。 |
| 自动战斗 | 暂缓 | Milestone 9 暂不做。 |

## 近期开发顺序

1. 先在 disposable save 验证 66-script hotfix 真实 compile/Harmony，并覆盖普通 Check、adjacent、AutogetOnly/GetAdjacentAction 与至少 100 turns；日志不得再出现 `CheckForAdjacent_Patch`、`ParameterInfo.GetTypeInfoCount`、`PlatformNotSupportedException` 或 RunSegment 异常循环。

2. 继续验证 Batch 3–8A：Tidy 的本地换区/上下楼/传送/world map 往返、三种 Rest、手动取消、威胁中断和无重放矩阵；Auto-dig 的两次 bump、装备槽/不可卸装备、墙/门/creature、能量/Drill/EMP、敌对财产确认和 Workshop `3602041641` 共存；以及 Wiki、Psychometry、Watervine/blocked-path 与其他 Workshop 共存。

3. 完成三类禁用/物理卸载存档矩阵，再进入发布候选收口。

## 暂不做

- Milestone 9 自动战斗。
- ammo recovery。
- 混合液体合并。
- 自动确认交易。
- 直接把拾取物换成水。
- Steam Deck 特化。
- 网络 Wiki 依赖。
- 默认写 journal note。

## 文档分工

- `README.md`：仓库入口和当前范围。
- `UserGuide.zh-CN.md`：玩家怎么用。
- `RulesAndPipelines.zh-CN.md`：规则如何计算。
- `TestPlan.zh-CN.md`：后续测试动作。
- `Milestones.zh-CN.md`：当前完成/未完成列表。
- `WorkshopModSurvey.zh-CN.md`：与 Workshop 功能对照。
- `Uninstall.zh-CN.md`：卸载和存档痕迹说明。
- `MaintainabilityAudit.zh-CN.md`：过度安全/原子化、性能和前向瘦身边界。
