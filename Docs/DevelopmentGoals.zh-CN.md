# Qud Autopilot 开发目标

更新日期：2026-07-11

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
   - Trade UI 只选择，不自动成交。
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
| 安全/卸载 | 已完成 | footprint audit、prepare uninstall、无自定义存档类型原则。 |
| 规则系统 | 已完成，需要降复杂度 | 高级 JSON + 简化白名单 + profile；玩家可配置但菜单仍偏复杂。 |
| 自动拾取 | 已完成，需要继续实测 | 附近拾取、区域拾取、原版 autoget hook、铜线、玩家掉落物/超重/液体容器策略。 |
| 自动拆解 | 已完成，需要继续实测 | 预览/执行、拾取后可选拆解、最高 bit tier、玩家制作物保护、scrap key 归一。 |
| 自动交易 | 已完成，需要继续实测 | Trade UI 选择卖出/买入、Zone Trade 安全浏览；不自动确认交易。 |
| 装备维护 | 已完成 | 反应式装弹、手动装弹/卸载、低电量换最高电量兼容 cell。 |
| 液体/Tidy Pack | 已完成，需要触发策略重做 | 纯液体集中、reserve、液体电池补充、Safe Stack。自动触发不应太频繁。 |
| 本地信息/Wiki | 已完成，需要 UI polish | 本地 blueprint/XML 面板、item action、增强物品信息。 |
| Importance markers | 已完成，需要 polish | 未读书、未学 data disk、低电量、商人、传奇、水仪式、任务、trainer、restocks。 |
| Journal note | 可选完成 | 重要目标 note、当前位置 note；默认关闭，因为会改变原版存档内容。 |
| Psychometry/烹饪 | 已完成 | 主动 Psychometry 批量确认；烹饪食材效果提示。 |
| 自动探索 | 已完成，需要实测 | 远处非追击感官敌人不打断、停止原因、探索前轻量准备。 |
| 自动挖掘 | 安全暂停 | 只保留 carried Drill 工具检测；直接挖墙动作待实现。 |
| 自动战斗 | 暂缓 | Milestone 9 暂不做。 |

## 近期开发顺序

1. 规则菜单降复杂度。
   - 自动拾取、自动拆解、自动购买、自动出售是唯一需要玩家选择/过滤规则的系统。
   - preview 和执行必须同源，减少“看起来会跳过但执行会处理”的情况。

2. Trade UI 和 Zone Trade 实测。
   - 验证买入/卖出选择数量。
   - 验证 totals 刷新。
   - 验证同伴、奴隶、玩家拥有生物、玩家容器、非商人库存排除。

3. Tidy Pack 自动触发重做。
   - 当前拾取后触发太频繁。
   - 候选策略：每日一次、睡眠/长休后、切区后，或只保留手动执行。

4. Auto-dig 无 part 方案。
   - 玩家撞墙时检查背包/装备中已识别 `Drill` 工具。
   - 对目标墙执行一次等价挖掘动作并耗费一回合。
   - 不添加 `Digging` part，不修改武器 part，不授予 activated ability。

5. 原版 message log 降噪。
   - 参考 `You Pass by.. Nothing!`。
   - 先做独立开关，只过滤低价值重复消息。
   - 不隐藏战斗、敌人、危险、任务、交易提示。

6. 本地 Wiki / Look UI polish。
   - 让物品 context/action 入口更稳定。
   - 继续完善 `[quest]`、`[trainer]`、`[restocks]` 判定。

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
