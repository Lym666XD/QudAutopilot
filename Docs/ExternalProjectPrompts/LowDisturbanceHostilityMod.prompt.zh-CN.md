# 独立低打扰 / 敌意调整 Mod 调研 Brief

更新日期：2026-07-13

- Status：`external concept`
- 独立 mod ID / repository：TBD
- 不属于 QudAutopilot，也不属于 QudTweaker 的当前实现或发布承诺
- 产品定位是探索干扰与敌意语义调整，不描述为作弊 Mod
- 本文件只保存未来会话的调查边界；本仓库不实现 command、option、Harmony patch 或存档状态

## 目标

调查两个必须可独立开关的层次：

1. 减少敌对生物对探索、移动、等待和休息的无谓打断；
2. 可选地降低部分普通生物主动攻击玩家的倾向。

第二层风险更高。默认必须保护剧情、任务、Boss、阵营、个人仇恨和玩家主动攻击后的反击语义。

## 工作位置

- Mods：`~/Library/Application Support/com.FreeholdGames.CavesOfQud/Mods`
- 游戏：`~/Library/Application Support/Steam/steamapps/common/Caves of Qud/CoQ.app`
- Workshop：`~/Library/Application Support/Steam/steamapps/workshop/content/333640`
- 参考 Workshop：[`2228844006`，You see a cave spider and that's okay](https://steamcommunity.com/sharedfiles/filedetails/?id=2228844006)

已知参考行为需要重新验证：它不是把 cave spider 永久变成中立，而是让远处蜘蛛不打断移动/等待，进入近战范围后仍会打断。未来调查必须核对当前页面、本地 Workshop 文件和当前游戏 API。

## 硬约束

- 不增加自定义物品、怪物、阵营、任务或地图。
- 不向存档对象附加自定义 `IPart`、`Effect`、`GameSystem` 或必须依赖 mod 才能反序列化的类型。
- 优先原版 Options、事件或最小 XML merge；Harmony 只在没有稳定事件时使用。
- 关闭/卸载后恢复原版未来行为；不永久修改 faction reputation、personal feeling 或 `Brain.Hostile`。
- 不全局把 `IsHostileTowards` 改为 false。
- Boss、任务目标、正在接近/瞄准/射击、玩家刚攻击过和已有个人仇恨的对象应继续打断或反击。
- “减少打断”和“降低主动敌意”必须是两个开关；后者必须有白名单/黑名单和强排除。
- 必须审计与 QudAutopilot autoexplore hostile filter 的重叠和 Harmony 顺序。

## 必查 API / 行为

- `OptionAutoexploreIgnoreDistantEnemies`、`IgnoreEasyEnemies` 当前作用；
- `GetHostileWalkRadiusEvent`、`ArePerceptibleHostilesNearby`；
- autoexplore、AutoMove、Wait、Rest、长距离旅行的各自中断路径；
- 可配置距离 1/2/3/5/8；
- 普通非任务、非 Boss 生物的运行时 hostility/feeling query 修正；
- 个人仇恨、被攻击后反击、瞄准/射击/主动接近的优先级；
- Workshop `2228844006` 的本地源码、当前编译状态和可借鉴范围；
- 与 QudAutopilot、Autoexplore+ 和其他同类 mod 的冲突。

## 第一份交付

在任何实现前先提交中文 Markdown，至少包含：

1. 本体 API/XML 与 Workshop 证据；
2. “只减少打断”和“真正减少敌意”的区别；
3. 推荐、备选和不推荐方案；
4. 卸载安全、存档脚印、任务和平衡/兼容风险；
5. 建议选项与默认值；
6. 有 mod、无 mod、重装矩阵；
7. 需要用户确认的少量产品选择。

在用户明确批准以前，不写 C# 或 XML 功能代码。
