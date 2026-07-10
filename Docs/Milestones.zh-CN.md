# Qud Autopilot Milestones

更新日期：2026-07-10

本文档只记录当前还需要关注的 milestone。大量已经稳定完成的子项不再逐条保留。

## 已完成的基础能力

- [x] 本地 mod manifest、README、中文文档。
- [x] 统一主菜单 `QudAutopilot_OpenMenu`。
- [x] 无持久化命令路由：Harmony 拦截命令，不默认给玩家安装 command listener part。
- [x] 外部规则和状态目录：`Config/rules`、`Config/state`、`Logs`。
- [x] `.gitignore`：不跟踪本机日志、运行状态、`.DS_Store`、构建/反编译产物。
- [x] 日志、路径面板、debug dump、重复日志折叠。
- [x] 安全扫描、footprint audit、prepare uninstall。
- [x] 禁用/删除 mod 后主存档读取和保存未崩溃；当前主存档 `ModsEnabled` 为空。

## 已实现的功能模块

- [x] 高级 JSON 规则：pickup、disassemble、sell、buy、unload、charge、liquids。
- [x] 简化规则菜单：pickup、disassemble、buy、sell 白名单和策略。
- [x] 规则 profile：`default`、`minimal-safe`、`tinker`、`rifle-looter`、`merchant-run`。
- [x] 规则编辑器：从当前物品创建 pickup allow/deny、disassemble、sell、buy 规则。
- [x] 附近拾取、区域拾取、Zone Loot 浏览器、原版 autoget hook、铜线拾取。
- [x] 自动拆解：预览/执行、拾取后可选拆解、最高 bit tier、玩家制作物保护。
- [x] Trade UI 自动选择：卖出候选、买入候选，不自动确认交易。
- [x] Zone Trade：当前 zone 商人库存浏览，排除同伴/玩家拥有对象/非商人。
- [x] 装备维护：反应式装弹、手动装弹、卸载、低电量换兼容 cell。
- [x] Tidy Pack：纯液体集中、液体电池补充、Safe Stack。
- [x] 本地 blueprint/XML 面板、item action、本地物品信息增强。
- [x] Importance markers：未读书、未学 data disk、低电量、商人、传奇、水仪式、任务、trainer、restocks。
- [x] 可选 journal note：重要目标和当前位置，默认关闭，并提供清理。
- [x] 批量 Psychometry prompt。
- [x] 烹饪食材效果提示。
- [x] Autoexplore+ 风格远处非追击敌人忽略、停止原因、探索前轻量准备。

## 仍需测试或打磨

| 项目 | 状态 | 下一步 |
|---|---|---|
| 规则 UI | 可用但偏复杂 | 把 pickup/disassemble/trade 规则入口继续压缩，强化 preview 与执行同源。 |
| Trade UI sell/buy | 已实现 | 继续实测选择数量、totals 刷新、退出交易状态。 |
| Zone Trade | 已实现 | 继续实测商人/同伴/容器/非商人的排除边界。 |
| 自动拾取 | 已实现 | 继续实测玩家掉落物、owned、container、超重、液体容器。 |
| 自动拆解 | 已实现 | 继续实测 nuclear cell / 高阶 bit / 玩家制作物 / modded item。 |
| Tidy Pack 自动触发 | 需要重做 | 改成长间隔触发，暂不建议长期常开拾取后自动整理。 |
| 本地 Wiki/Look UI | 可用 | 继续 polish item action / context menu 入口。 |
| 原版 message log 降噪 | 未完成 | 做独立开关，优先处理 watervine/blocked path 重复消息。 |
| Auto-dig | 安全暂停 | 改成撞墙时用背包工具直接挖一次，不加 part。 |

## 暂缓/取消

- [ ] Milestone 9 自动战斗：暂缓。
- [x] Ammo recovery：取消，影响游戏平衡。
- [x] Steam Deck 特化：取消，当前无法测试。
- [x] 混合液体合并：暂不做。
- [x] 全 blueprint 模拟：撤下，临时创建对象风险和卡顿不适合作为常规测试。

## 当前建议顺序

1. 规则 UI 降复杂度。
2. Trade UI 买/卖与 Zone Trade 实测。
3. Tidy Pack 自动触发改成长间隔。
4. Auto-dig 无 part 直接挖墙。
5. 原版 message log 降噪。
6. 本地 Wiki/Look UI 与 importance markers polish。
