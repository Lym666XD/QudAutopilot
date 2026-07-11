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
   - auto-dig 已暂停旧方案，因为临时 `Digging` part 会反复授予原版 `Dig` ability。
   - ammo recovery 已取消，因为影响平衡。

## 当前功能状态

| 模块 | 状态 | 说明 |
|---|---|---|
| 入口/菜单 | 已完成 | `QudAutopilot_OpenMenu` 统一入口，大部分功能不再占 keybind。 |
| 日志/路径/调试 | 已完成 | 外部日志、路径面板、debug dump、重复日志折叠。 |
| 安全/卸载 | `implemented`，待完整卸载矩阵 | loaded-scope footprint audit、prepare uninstall、无自定义存档类型原则；不能替代物理移除 mod 后的读档测试。 |
| 规则系统 | 已完成，需要降复杂度 | 高级 JSON + 简化白名单 + profile；玩家可配置但菜单仍偏复杂。 |
| 自动拾取 | `implemented`，Batch 3 静态验证通过 | Autoget 服从 fresh vanilla capability veto；附近/区域拾取已单步化并限制 topology/path budget。墙门、能量与中断仍待游戏内验证；铜线特例已退役。 |
| 自动拆解 | `implemented`，需要继续实测 | 手动预览/执行、最高 bit tier、玩家制作物保护、scrap key 归一保留；pickup 后同步批量触发因动作预算暂时 `safe-paused`。 |
| 自动交易/商人服务 | `implemented`，Batch 4A 静态验证通过、游戏内待验证 | Trade UI 选择卖出/买入、Zone Trade 安全浏览且不自动确认 `Offer`；可选空交易入口过滤与现代 TradeScreen 批量维修/充能默认关闭，按原版链逐项提交。 |
| 装备维护 | `implemented`，Batch 4 静态验证通过、游戏内待验证 | reload 保留；Charge 每次一个原版 Replace Cell 并按最终 socket 结算；ammo unload 走完整原版 action，cell unload 走原版 remove 子事务。原版 partial failure 与 cell 外层事件缺口已公开。 |
| 液体/Tidy Pack | `implemented`，Batch 4 静态验证通过、游戏内待验证 | 只处理六种 common 纯液体，单次原版 `MixWith` + 守恒/回滚/进程锁；Safe Stack 只调用原版 `CheckStack`。手动按钮保留，zone/rest toggle 已有但事件调度待 Batch 8。 |
| 本地信息/Wiki | `implemented`，披露边界待 Batch 6 | item action 已避免新增持久属性；未鉴定三层防剧透尚未完成。 |
| Importance markers | `implemented`，信号矩阵待 Batch 5 | 显示路径已受总开关控制；merchant/quest/trainer/restocks 语义仍需重建。 |
| Journal note | 默认关闭；部分 `safe-paused` | important-target 新 note 暂停；既有 note/当前位置 note 的清理入口保留。 |
| Psychometry/烹饪 | 部分 `implemented` | 烹饪提示保留；Psychometry 尚待恢复原版 activation/cooldown/Reality Distortion 门槛。 |
| 自动探索 | 静态作用域已收口，游戏内待验证 | 远敌过滤覆盖 autoexplore 及其嵌套 autoget，不覆盖 standalone AutoAct；停止原因与准备流程待回归。 |
| 自动挖掘 | 安全暂停 | 只保留 carried Drill 工具检测；直接挖墙动作待实现。 |
| 自动战斗 | 暂缓 | Milestone 9 暂不做。 |

## 近期开发顺序

1. 审阅并在 disposable save 验证 Batch 3：vanilla/其他 mod veto、墙门绕路、一次一动作、路径预算与中断清理。

2. 在 disposable save 验证 Batch 4 的 Charge/Safe Stack/Unload/common-liquid 事务，以及 Batch 4A 的交易入口、批量维修/充能、输入/UI 刷新和两个 Workshop 共存；随后推进 Batch 5–6 的 marker、Wiki 与 Psychometry 边界。

3. Batch 7：原版 message log 降噪与缓存/节流。
   - 参考 `You Pass by.. Nothing!`。
   - 先做独立开关，只过滤低价值重复消息。
   - 不隐藏战斗、敌人、危险、任务、交易提示。

4. Batch 8：按已确认策略在真实 zone change 与至少运行一回合的 `r`/`r+`/`z` 休息后排队 Tidy；敌对打断清 pending。

5. Batch 8A：优先用原版自动装备工具；第一次 bump 只装备，下一次 bump 再由 vanilla 挖掘，不安全的 contextual attack 保持关闭。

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
