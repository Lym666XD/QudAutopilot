# 已订阅 Workshop Mod 调研

更新日期：2026-07-10

本文件根据本机 Workshop 内容生成：

`~/Library/Application Support/Steam/steamapps/workshop/content/333640`

本轮扫描到 `45` 个订阅项，比上一版新增 `16` 个：

`1132836945`, `1625590288`, `2193656599`, `2238973374`, `2267887785`, `2598364703`, `3036277262`, `3170233952`, `3213911728`, `3312620817`, `3339009682`, `3378838111`, `3395456880`, `3397662971`, `3507307896`, `3700210376`

本次扫描的订阅目录仍然没有发现 `.dll` 文件；可读内容主要是 C#、XML、JSON、图片资源和 Workshop 描述。

## 总体结论

- 最值得复用的自动化入口仍然是 Harmony patch、`CommandEvent`、`InventoryActionEvent`、`OwnerGetInventoryActionsEvent`、`AutoexploreObjectEvent` 和运行时 `OngoingAction`。
- 很多现有 QoL mod 会通过 `PlayerMutator`、`IPlayerPart`、`IScribedPart` 或 `IPlayerSystem` 把自定义类型写入存档。它们功能上值得参考，但默认实现不适合我们的“卸载后尽量无痕”目标。
- 近期新增订阅里，`M32's QoL` 与我们目标重叠最大：区域商人交易、自动拾取、液体集中、卸载弹药/电池、自动堆叠库存。它同时暴露了后续必须规避的风险：误交易同伴库存、自动拾取从临时储物箱拿回东西。
- `Sundries` 的模块化和默认关闭策略很适合我们学习；它的“批量 Psychometry”“忽略 tinkering mod 的 scrap 匹配”“阻止 Take All 拿垃圾”值得加入 backlog。
- 社区反复提到的痛点集中在库存/交易、自动拾取/区域战利品、自动拆解、自动装弹、自动挖掘和日志降噪。

## 与 Qud Autopilot 当前功能对照（2026-07-10）

本轮额外查看了线上 Workshop 页面/评论，并结合本地源码对比。结论是：`Qud Autopilot` 已经覆盖了 M32/QudUX/Sundries/Manage Liquids/Zone Loot List 的大部分非战斗 QoL 方向，但实现策略更保守：统一菜单、外部 JSON、运行时 patch，不默认给玩家、NPC、物品或 game system 写入我们的自定义持久化类型。

| 功能领域 | Workshop 对标 | Qud Autopilot 当前状态 | 差异/风险 | 后续建议 |
|---|---|---|---|---|
| 统一入口 / 少按键 | `Caves of Quick Menu`、`QudUX` | 已实现 `QudAutopilot_OpenMenu` 主菜单，大部分功能开关和执行入口在菜单内，Options 只保留全局/日志/安全项。 | Quick Menu/QudUX 使用玩家 listener part；我们继续用 Harmony 命令路由。 | 保持少按键策略；后续只把真正高频的一步动作留快捷键。 |
| 自动拾取 / 区域拾荒 | `QudUX`、`Autoget Anything`、`Zone Loot List`、`M32's QoL`、`Pick That Up!`、`Autoget Blacklist` | 已实现 nearby/zone pickup、原版 autoget hook、铜线拾取、zone loot browser、规则编辑、玩家掉落物/超重/液体容器策略。 | M32 评论区有“autoloot 从玩家箱子拿回物品”风险；Zone Loot List 用 beacon part。我们默认跳过容器、owned、creature、stasis，并用运行时 AutoAct。 | 继续简化规则 UI；Tidy Pack 自动触发改成长间隔/低频策略，不在每次拾取后触发。 |
| 自动拆解 | `Auto Disassemble Rifles`、`Sundries`、`Recoverable Item Mod Bits` | 已实现手动/拾取后自动拆解、最高 bit tier 保护、robot limb / modded item scrap key 归一、规则 dry-run。 | XML 把物品标 scrap 的方案简单但会改全局规则；我们用外部 JSON，不写原版 scrap toggle 到存档。 | 继续 polish 拆解规则 UI；把 disassembly candidates 测试放在拆解模块，不放 Tidy Pack。 |
| 自动交易 / 待售 / 购买 | `M32's QoL`、`Shopping List`、`Zone Loot List` | 已实现 Trade UI 一键选择出售/购买候选、Zone Trade 安全商人浏览、sell/buy 白名单、保留水和超重策略提示；不自动确认交易。 | M32 zone trade 评论区有误含同伴库存风险；Shopping List 持久化购物清单不适合默认照搬。 | 增加更像购物清单的目标匹配和水量 reserve 执行；保留“只选择、不成交”的安全边界。 |
| 液体 / 堆叠 / Tidy Pack | `Manage Liquids`、`Consolidate Liquids`、`Fluid Storage`、`M32's QoL` | 已实现纯液体集中、reserve、液体电池填充、危险液体排除、Safe Stack，并合并为 Tidy Pack。 | M32 评论区近期有液体容器堆叠导致容量/饮用异常的反馈；混合液体整理风险高。 | 不做混合液体合并；自动 Tidy Pack 触发改成长冷却，例如每日或睡眠/切区后再讨论。 |
| 装备维护 | `Automatically Reload`、`M32's QoL` | 已实现反应式装弹、手动装弹、卸载全部、低电量自动换背包中最高电量兼容 cell、手动充能。 | 不做 ammo recovery；它会影响平衡。 | 继续保持装备维护为低风险自动化；更多设备只靠实测补边界。 |
| Psychometry / 烹饪 | `Sundries`、`QudUX` | 已实现 Sundries 风格主动 Psychometry 时批量确认、烹饪食材效果提示。 | 批量学习会改变原版已学 recipe 状态，但不写我们的自定义 part。 | 后续只做 UI polish，不默认后台自动触发。 |
| 信息 / 本地 Wiki | `Let Me Wiki That For You`、`Show Weapon, Item Stats`、`Highlight unread`、`QudUX` | 已实现本地 blueprint/XML 面板、item action 入口、武器/弹匣/电池/液体/parts/tags 信息、未读书/未学盘/低电量/重要目标标记。 | 仍不是网络 wiki；现代 Look UI 深度入口还可以更自然。 | 继续做 item action / Look UI polish，默认保持本地 XML 而非网络链接。 |
| 重要目标 / 位置 note | `You Spot a Legendary!`、`Automatic Player Location Note`、`Parasang Region` | 已实现运行时 importance markers、可选重要目标 journal note、可选当前位置 note、parasang 3x3 标记。 | `You Spot a Legendary!` 给 `GivesRep` 对象加 part；我们不照搬。Journal note 是原版持久内容，所以默认关闭。 | 继续增强 `[quest]`、`[trainer]`、`[restocks]` 的可靠信号；note 功能维持 opt-in。 |
| 自动探索 | `Autoexplore+` | 已实现远处非追击额外感官 hostile 不打断探索、停止原因日志、autoexplore 前轻量准备。 | Autoexplore+ 评论里有“不生效”反馈，说明诊断很重要。 | 加更多 stop reason 解释和测试材料。 |
| 自动挖掘 | `Auto Digging Tool` | 当前安全暂停：只保留 carried Drill 工具检测和日志，不再 patch `PathAsBurrower`，不再临时添加 `Digging` part。 | Auto Digging Tool 作者评论也提到“不加 Drill part / 直接 Dig ability”效果不好；我们旧实现会反复授予 `Dig` ability。 | 下一版改成“玩家撞墙时用背包挖掘工具对墙执行一次等价挖掘动作并耗费一回合”。 |
| 日志降噪 | `You Pass by.. Nothing!`、`Sundries` | 已实现 Qud Autopilot 自身日志折叠和自动化摘要。 | 目前还没有完全 patch 原版 message log 的 watervine / blocked path 等重复文本。 | 参考 `You Pass by.. Nothing!` 做可选原版消息过滤，但必须避免隐藏危险消息。 |
| 自动战斗 | `Automated fight and movement` | 暂缓。 | 战斗托管和平衡/误伤风险高。 | Milestone 9 暂不做，等非战斗功能稳定后再说。 |

当前最大的差距不是“功能有没有”，而是四个工程化问题：规则菜单仍偏复杂、Trade UI 买卖还需要更多实测、auto-dig 需要无 part 的直接挖墙实现、原版重复 message log 还没真正过滤。

## 新增订阅项重点

| Workshop ID | 名称 | 功能 | 实现/状态 | 对 Qud Autopilot 的参考价值 |
|---|---|---|---|---|
| `1132836945` | Joppa Chests Aren't Stealing | Joppa 不再把玩家拿箱子物品视作偷窃。 | 数据补丁，偏作弊/规则修改。 | 可作为“自动拾取避免偷窃”反例：我们应默认检测所有权，而不是取消规则。 |
| `1625590288` | Ground Dots Mod | 改地表点状纹理，提升视觉风格。 | 资源/贴图类。 | 非自动化核心；可忽略。 |
| `2193656599` | BetterTime | 显示更直观的昼夜进度和 12/24 小时时钟。 | patch `Calendar.getTime`，在状态栏/睡眠/切区时使用简化显示。 | 可参考“轻量信息增强”：时间信息应进入我们的状态摘要或 HUD 扩展。 |
| `2238973374` | Recoverable Item Mod Bits | 让物品改造消耗的 bits 也进入拆解回收结果。 | `GlobalConfig.json` 配置项。 | 自动拆解预览应明确是否计算 item mod bits，避免玩家误判收益。 |
| `2267887785` | Higher Starting Stats | 新增高属性开局 genotype。 | XML 数据改动，偏作弊。 | 不纳入核心。 |
| `2598364703` | Caves of Quick Menu | 一个快捷菜单 hub，用一个按键访问库存、角色、技能、日志、任务、装备等界面。 | `PlayerMutator` 给玩家加命令监听 part；Workshop 2025-07-23 更新。 | 我们可以参考少按键命令面板，但命令路由应继续使用 Harmony，不给玩家加 part。 |
| `3036277262` | Village Finder | 在世界地图上路过村庄时大幅提高发现几率。 | 玩家 part 处理 `EncounterChanceEvent`，读 journal note 的 `villages` 属性。 | 可参考位置/POI 辅助，但默认不改探索概率；更适合做“已知地点提示/自动 note”。 |
| `3170233952` | Fluid Storage | 扩展液体容器容量和重量倍率：waterskin/canteen/camel bladder/jug/catch basin/jerrycan/Kleine bottle。 | XML 新物品和 `AdjustLiquidWeight` part。 | 液体整理算法应按容器容量、液体重量倍率、穿戴状态和风险排序。 |
| `3213911728` | submodule-management | 条件启用 XML 子模块的 helper。 | Workshop 描述说明功能已进入本体，mod 已 deprecated。 | 我们不应依赖它；可改用本体 mod manifest/submodule 能力。 |
| `3312620817` | Recoverable Arrows | 箭矢有概率不损坏，命中生物可在尸体上回收，未命中可落地回收。 | 自定义 projectile/pincushion/player parts；提供 uninstall keybind；Workshop 2024-08 更新。 | 自动拾取/弹药管理可参考“回收弹药”需求；默认不应给投射物/生物写自定义 part。 |
| `3339009682` | Sundries | 小型模块化 QoL：阻止自动拿装饰/城镇水/垃圾、满电池显示 Max、招募失败显示公式、robot limb 统一 scrap、modded item scrap 归一、recipe 命名、item hauling、批量 Psychometry。 | 多个 Harmony patch；item hauling 使用玩家 `IPlayerPart`；每个功能默认关闭；Workshop 2025-05-22 修复 1.0.4 freeze，评论区 2025-07 作者仍会修 bug。 | 强参考：模块化配置、批量 Psychometry、scrap 归一、Take All 垃圾过滤、消息解释。 |
| `3378838111` | Parasang Region | 在 parasang 名称后加 N/NE/C 等 9 宫格区域标记，可在 lost 时隐藏，可要求 Mind's Compass。 | patch `Zone.DisplayName`，不写自定义对象。 | 自动位置 note 和区域拾荒可复用这种 9 区域表示。 |
| `3395456880` | You Pass by.. Nothing! | 隐藏 “You pass by ...” 以及可选 wade/swim 消息。 | patch `Physics.EnterCell` 和 `LiquidVolume.ProcessContact`，临时设置 terse。 | 我们应做日志降噪/自动化摘要，避免刷屏。 |
| `3397662971` | Reasonable Gameplay Options | 一组规则/信息改动：投掷命中改造、盾牌挡远程、robot limb 修复、mod slots/relic mods、消息显示等。 | 多个可选 Harmony patch，Options 默认部分开启。 | 信息显示和“失败原因/公式解释”有参考价值；核心自动化不应混入平衡改动。 |
| `3507307896` | You Spot a Legendary! | 首次渲染传奇/水仪式 NPC 时提示，可中断 autoexplore，可自动加 journal note。 | 给 `GivesRep` 对象 `RequirePart`；journal note 默认开启。 | 我们可以做“重要目标提醒”，但默认不能给 NPC 加 part；journal note 必须默认关闭。 |
| `3700210376` | M32's QoL | 区域商人交易、移动自动拾取、液体集中、卸载弹药/电池、打开库存/交易时自动堆叠。 | 玩家 `IScribedPart` + Harmony；2026-04 发布更新；评论区 2026-07 报告 zone trade 会误含同伴库存、autoloot 会拿出玩家箱子里的物品。 | 强参考：功能组合和 UX；强警示：必须过滤同伴/容器/所有权/玩家丢弃物，避免写入存档属性。 |

## 完整功能清单

| Workshop ID | 名称 | 功能摘要 | 对我们的意义 |
|---|---|---|---|
| `1132836945` | Joppa Chests Aren't Stealing | 取消 Joppa 箱子偷窃风险。 | 只作为所有权检测反例。 |
| `1134036260` | Caves of Qud Expanded | 大型内容扩展：genotype/subtype、装备、义体、技能、平衡和人口表。 | 兼容性测试对象，不是自动化参考核心。 |
| `1440350071` | Auto Disassemble Rifles | 把 desert rifle 标成 scrap，方便自动拆解。 | 说明某些拆解规则可用 XML 达成；我们的版本应做可配置规则。 |
| `1625590288` | Ground Dots Mod | 地形点状视觉资源。 | 忽略。 |
| `1804499742` | QudUX | 大型 UX 改进：库存、烹饪、制造库、autoget 管理、快速拾取、商人补货信息、统计等。 | UI/流程强参考，但玩家 part 和存档写入策略不适合照搬。 |
| `1875037333` | Autoget Anything | 列出当前画面已发现物品并标记自动拾取。 | 区域拾荒选择器参考。 |
| `1895937302` | Consolidate Liquids | 在液体容器动作里集中同类纯液体。 | 简单液体管理参考。 |
| `1911715379` | Automated fight and movement | 一步近战最近敌人、射击最近敌人、走向目标，带 HP 阈值。 | 自动战斗最小动作模型参考。 |
| `2193656599` | BetterTime | 昼夜条和时钟显示。 | 信息增强/状态摘要参考。 |
| `2238973374` | Recoverable Item Mod Bits | 拆解可回收 item mod bits。 | 自动拆解收益预览应支持 mod bits。 |
| `2267887785` | Higher Starting Stats | 高属性开局。 | 不纳入。 |
| `2418909348` | Copper Wire Auto-Pickup | Argyve 铜线任务期间自动拾铜线，支持最小长度。 | 铜线自动拾取直接参考。 |
| `2462160816` | Hexagun | 按手数量增加 missile slots。 | 结构性角色修改，暂不纳入。 |
| `2550606723` | AutoPickDaggers | 自动拾取短刃/匕首类物品。 | 类别过滤参考。 |
| `2558297122` | Toggle Autoget | 全局自动拾取开关和快捷键。 | 自动化总开关参考。 |
| `2598364703` | Caves of Quick Menu | 快捷菜单 hub，少按键访问常用界面。 | 后续可参考其命令面板组织方式。 |
| `2721168249` | Auto Drop Bedding | Make Camp 后自动铺 bedroll，campfire 菜单加铺床动作。 | 上下文自动化参考。 |
| `2918530450` | Zero Carried Weight | 携带重量归零。 | 作弊示例，不纳入。 |
| `3013535764` | Improved Combat Tooltips | 浮动战斗反馈、伤害/穿透/格挡/XP 信息。 | 自动战斗解释和信息聚合参考。 |
| `3036277262` | Village Finder | 提高发现村庄的世界地图 encounter 几率。 | POI/位置辅助参考，默认不改概率。 |
| `3072722000` | More Moddable Tinkering | 增加可安装 item mod 数量。 | Options 驱动 patch 示例。 |
| `3092205971` | Shopping List | 角色购物清单、扫描区域商人、提示/高亮目标物品。 | 商人扫描和目标匹配强参考。 |
| `3106631574` | Automatically Reload | 空枪射击时自动执行 reload。 | 反应式自动装弹参考。 |
| `3170233952` | Fluid Storage | 扩展液体容器容量和重量效率。 | 液体整理容器评分参考。 |
| `3213911728` | submodule-management | 已 deprecated 的 XML 子模块 helper。 | 不依赖；使用本体能力。 |
| `3300989737` | Highlight unread | 未读书籍/未学数据盘显示标记。 | 标记功能参考；避免给每件物品加 part。 |
| `3302350080` | Zone Loot List | 列出区域已知战利品，按重量/价值排序，选中后 autoexplore 拾取；也有丢弃辅助。 | 区域拾荒、价值重量排序、丢弃推荐强参考。 |
| `3312620817` | Recoverable Arrows | 箭矢回收与卸载清理。 | 弹药回收/投射物状态参考；默认不写自定义 part。 |
| `3316416182` | Manage Liquids | 合并液体、保留指定量、补液体电池、处理酸/岩浆/容器优先级。 | 液体整理算法最重要参考。 |
| `3339009682` | Sundries | 模块化小 QoL：Take All 过滤、scrap 归一、批量 Psychometry、item hauling、显示公式等。 | 后续 backlog 强参考。 |
| `3342676536` | Let Me Wiki That For You | 在物品描述里加 Wiki 按钮。 | 本地 XML/Wiki 按钮参考。 |
| `3371639487` | Show Weapon, Item Stats | 武器/物品/液体/弹药/充能/状态等信息增强。 | 本地信息面板和 tooltip 参考。 |
| `3378838111` | Parasang Region | 区域名加 9 宫格方位标记。 | 自动位置 note 和路径提示参考。 |
| `3381719962` | Autoexplore+ | 额外感官发现的远处非追击敌人不打断自动探索。 | 自动探索中断规则参考。 |
| `3386397574` | Endless EXP Scaling | 按目标 tier 调整经验收益。 | 不纳入。 |
| `3395456880` | You Pass by.. Nothing! | 隐藏重复路过/涉水/游泳消息。 | 日志降噪参考。 |
| `3397662971` | Reasonable Gameplay Options | 投掷、盾牌格挡、robot limb 修复、mod slots/relic mods、消息显示。 | 信息解释可参考，平衡改动不并入核心。 |
| `3403942187` | More Modding Goodies! | Modder library：bug fixes、wishes、C# wish、ongoing action helper、日志工具。 | 调试和长动作基础设施参考，不作为强依赖。 |
| `3413952216` | Pick That Up! - AutoLoot | 在物品动作里切换某类物品自动拾取。 | per-item/per-blueprint 规则 UI 参考。 |
| `3507307896` | You Spot a Legendary! | 发现传奇/水仪式 NPC 提示、中断 autoexplore、可加 journal note。 | 重要目标提醒参考；避免默认写 journal/part。 |
| `3600093370` | Automatic Player Location Note | 进入新区自动写/更新 journal note，可加区域方向。 | 可选位置记录模块，默认关闭。 |
| `3602041641` | Auto Digging Tool | 背包中有挖掘工具时让 autoexplore 可挖墙。 | 自动挖掘参考；默认避免给玩家/武器加 part。 |
| `3602864119` | FastScroll | 交易界面 Shift+滚轮快速滚动。 | 小型交易 UI QoL 参考。 |
| `3609451514` | Autoget Blacklist | 对已识别神器、食物、采集物、弹药等设置 autoget 黑名单。 | 负向规则和 per-blueprint 黑名单参考。 |
| `3700210376` | M32's QoL | 区域交易、自动拾取、液体集中、卸载弹药/电池、库存堆叠。 | 功能强参考；安全过滤和无痕实现必须重写。 |

## 优先借鉴方向

1. `M32's QoL` 的功能组合，但改成我们的无持久化路由和外部规则。
2. `Sundries` 的模块化、默认关闭、scrap 归一和批量 Psychometry。
3. `Zone Loot List` 的区域战利品排序与 pickup workflow。
4. `Manage Liquids` 的液体容器优先级和 reserve 设计。
5. `Caves of Quick Menu` 的少按键命令面板组织方式。
6. `You Pass by.. Nothing!` 的日志降噪理念。

## 初期避免

- 默认给玩家、NPC、投射物、物品添加自定义 `IPart` / `IPlayerPart` / `IScribedPart`。
- 默认创建自定义 object blueprint 后放入世界、库存或交易界面。
- 默认把自动拾取伸进所有容器；必须有“玩家临时储物箱/同伴库存/城镇拥有物”保护。
- 默认写 journal note；位置记录和传奇记录必须是明确 opt-in。
- 默认把作弊/平衡改动混入自动化核心。
