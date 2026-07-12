# Workshop 功能对照

更新日期：2026-07-12

本文件只保留和 `Qud Autopilot` 直接相关的 Workshop 对照。完整逐项清单已不再维护，避免文档和代码状态脱节。

本机订阅目录：

`~/Library/Application Support/Steam/steamapps/workshop/content/333640`

## 总结

`Qud Autopilot` 的定位不是复制某一个 QoL mod，而是把常用自动化集中到一个菜单、一套外部规则和一个安全边界里。

核心差异：

- 默认不向存档写入我们的自定义 object、part、effect、game system。
- 玩家规则和行为设置放在 `DataManager.LocalPath("QudAutopilot")` 下的外部 JSON，不是 mod 目录中的 `Config/state`，也不是物品/NPC 自身状态。
- 自动交易只帮玩家选择物品，不自动确认成交。
- 高风险功能宁可暂停，也不临时给玩家/武器/NPC 添加 part。

## 功能对照

| 领域 | Workshop 对标 | 我们当前状态 | 还差什么 |
|---|---|---|---|
| 统一入口 | `Caves of Quick Menu`、`QudUX` | 已实现 `QudAutopilot_OpenMenu`，多数功能收进分组菜单。 | 继续减少独立 keybind，只保留真正高频动作。 |
| 自动拾取 | `QudUX`、`Autoget Anything`、`Pick That Up!`、`Autoget Blacklist`、`M32's QoL` | Batch 3 已让 autoget 服从 vanilla veto，并把 Nearby/Zone Pickup 单步化；铜线特例已退役。 | 墙门、飞行、其他 mod veto、能量与中断矩阵仍待游戏内验证。 |
| 区域战利品 | `Zone Loot List` | 已实现当前 zone 候选浏览、排序、选择后运行时 AutoAct 拾取。 | 继续实测可达性和 owned/container 边界。 |
| 自动拆解 | `Auto Disassemble Rifles`、`Sundries`、`Recoverable Item Mod Bits` | 手动预览/执行、最高 bit tier 保护、scrap key 归一保留；pickup 后批量链暂时 `safe-paused`。 | 规则 UI 还需更直观；自动触发恢复前需要独立单步调度器。 |
| 自动出售/购买 | `M32's QoL`、`Shopping List`、`Zone Loot List` | 已实现 Trade UI 选择出售/购买候选、Zone Trade 安全浏览，不自动确认交易。 | 需要更多 Trade UI 实测；保留水量目前主要是提示和人工确认。 |
| 交易入口/商人服务 | `You're Not a Dromad!`、`Bulk Trader Services!` | Batch 4A clean-room 实现已通过编译/静态断言：默认关闭地隐藏空交易入口；现代 TradeScreen 批量维修/充能只处理玩家可见物品并按原版规则逐项提交。 | 外部前者会通过 `TradeUI.GetObjects` 提前执行 `Seen()`；后者 1.3.0 在 2.0.211.50 有两处 `CS0854`、选项 ID 错配、商人侧扫描和堆叠只处理一件等问题，不能原样复制；共存仍待实机验证。 |
| 液体整理 | `Manage Liquids`、`Consolidate Liquids`、`Fluid Storage`、`M32's QoL` | Batch 4B-2 只处理当前由原版注册的六种 common 纯液体：单次原版 `MixWith`、必要守恒观察、possible-partial 与首错停批；无字段 rollback/process lock。Safe Stack 排除所有液体对象并独立运行。 | 游戏内验证 veto、事件、partial failure 和第三方 handler；不做混合/稀有液体合并。 |
| 装备维护 | `Automatically Reload`、`M32's QoL` | reload 保留；手动 Charge/Unload 按快照逐项、Auto Charge 每回合一个；每项分别走原版 Replace Cell、ammo 完整 action 或 cell removal 子事务。 | 游戏内验证 veto、能量、partial failure 和第三方事件兼容；不做 ammo recovery。 |
| Psychometry/烹饪 | `Sundries`、`QudUX` | Batch 6 只从原版 ability command 触发：预飞/首次确认后恰一次原版 Activate，再规划并仅在集合变化时二次确认；没有独立 Preview/Run 旁路。 | 隔离/源码边界 harness 66/66；真实 ability/RD、Sundries 共存和 recipe 存档仍待验证。 |
| 本地信息/Wiki | `Let Me Wiki That For You`、`Show Weapon, Item Stats`、`Highlight unread` | Batch 6 已建立 Local Wiki 总开关 + 默认关闭 spoiler toggle；action/handler/final renderer 三层重验，Structured Preview 与 nested object 同步脱敏或显式 `[SPOILER]`。 | 隔离/源码边界 harness 66/66；现代/经典 inventory 返回与其他 Wiki action 共存仍待实测。 |
| 重要目标/位置 | `You Spot a Legendary!`、`Automatic Player Location Note`、`Parasang Region` | 已实现运行时 importance markers、可选 journal note、当前位置 note、parasang 3x3 标记。 | Journal note 继续默认关闭；增强 `[quest]`、`[trainer]`、`[restocks]` 信号。 |
| 自动探索 | `Autoexplore+` | 已实现远处非追击感官敌人不打断、停止原因日志、探索前轻量准备；旧方法级 Harmony wrapper 的 Rosetta 卡死已前向替换为单一 item-event return hook。 | hotfix harness 30/30；真实 autoexplore、停止原因与 Autoexplore+ 共存仍待复测。 |
| 自动挖掘 | `Auto Digging Tool` (`3602041641`) | Batch 8A 已实现窄范围手动 bump assistance：第一次只走原版 `AutoEquip`，下一次 bump 完整 vanilla 挖掘；不影响 autoexplore、不自动换回。 | 53/53 隔离/IL/源码边界通过；真实装备/能量/墙/Drill 和 Workshop 共存仍待验证。 |
| 日志降噪 | `You Pass by.. Nothing!`、`Sundries` | Batch 7 已删除全局 Terse/无效 liquid patch；外部 log dedup 与两个独立 default-off vanilla filter 分离。只隐藏 routine exact `Watervine`（无 seen/important/Brain），blocked path 按同 GameID/zone/player/blocker/text 的 3-turn 显示窗口折叠。 | Batch 7 harness 56/56、全 Scripts 编译通过；真实 UI、`3395456880` 共存和长时性能仍待验证。 |
| 自动战斗 | `Automated fight and movement` | 暂缓。 | Milestone 9 暂不做。 |

## 参考价值最高的 Mod

- `M32's QoL`：功能组合最接近我们，但 zone trade / autoloot / container stacking 的评论反馈说明必须非常保守。
- `Sundries`：模块化、默认关闭、批量 Psychometry、scrap 归一值得参考。
- `Zone Loot List`：区域战利品浏览和排序很有价值，但默认 beacon/持久方案不适合我们。
- `Manage Liquids`：液体容器排序、reserve、液体电池补充是液体模块核心参考。
- `QudUX`：UI 和 workflow 值得参考，但玩家 part / screen state 持久化策略不适合照搬。
- `Auto Digging Tool` (`3602041641`)：说明“背包工具参与挖掘”是明确需求，但其实现是本项目的反例边界；Qud Autopilot 不采用其 custom part/player mutation/pathability/command-listener 路线，只使用本体公开的原版 `AutoEquip` 事务。
- `You Pass by.. Nothing!`：证明 pass-by 降噪是真实需求，但它默认开启的主选项会通过全局 `Terse` 隐藏整类 pass-by。Qud Autopilot Batch 7 改为自己的独立 default-off exact-Watervine 开关。

## Batch 6 共存边界

- `Sundries` 的 mass Psychometry 与 Qud Autopilot 监听同一原版 command。Qud Autopilot 使用明确的 Harmony 优先级/先后关系：本功能开启时优先领取 command，避免双弹窗和双写入；本功能关闭时 fail-open，不阻止 Sundries 或原版。这是静态共存设计，不是真实订阅组合的已验证结果。
- Qud Autopilot 的 Local Wiki disclosure gate 只能约束自己的 action、panel 和 Structured Preview。`Let Me Wiki That For You` 等其他 mod 独立注册的网络 Wiki/action 可以使用原始 blueprint 打开外部页面，不会自动经过我们的未鉴定 toggle。测试防剧透时必须分别检查/关闭这些外部 action，不能用 Qud Autopilot 的 toggle 推断其他 mod 也已脱敏。

## Batch 7 与 `You Pass by.. Nothing!`

- Qud Autopilot 只 Postfix 原版 `Physics.SkipInPassingBy` 的单对象决策。即使 blueprint exact `Watervine`，只要有 runtime `SeenMessage`、`IsImportant()` 为 true（包括 QuestItem/Storied/玩家 mark 等原版重要信号）或存在 `Brain`，也保留；查询异常 fail-open。Gnawed/Chiliad/Bloody 等非 exact blueprint 始终保留。
- Workshop `3395456880` 的 `Hide 'You pass by ..' messages` 选项默认 Yes，它会在更外层临时切换全局 `Terse`，因此可以先于 Qud Autopilot 的精确决策隐藏整类 pass-by 消息。测试我们的 Watervine 开关时必须关闭该 Workshop 选项；否则“没看到消息”不能证明 Qud Autopilot 过滤生效。
- Blocked-path 过滤不使用全局 Terse，只替换普通地面 “The way is blocked by ...” 唯一 call；与 `3395456880` 的 pass-by 开关无关。两 mod 的真实 Harmony 顺序、UI 及长时性能尚未实机验证。

## Batch 8A 与 `Auto Digging Tool` (`3602041641`)

- 订阅源码会为玩家 `RequirePart<AutoDiggingTool_CommandListener>()`，根据背包 Drill 为玩家添加/移除原版 `Digging`，并可能向主武器添加自定义 `Rakiin_Drill : Drill`。它还 patch `GameObject.PathAsBurrower`，让持有工具的玩家被当作 burrower；这些路径会改变对象结构、玩家 pathability 或存档可见类型，不符合 Qud Autopilot 的默认卸载约束。
- 该 mod 的自定义 Drill 会把 `ChargeUse` 设为 0，并关闭 power-load、boot、EMP、power-switch 敏感性，还允许自定义 penetration bonus/HitsRequired。这属于明确的平衡/事务语义改变；Qud Autopilot 不复制这些字段或公式，也不把背包工具能力投射到当前武器。
- Qud Autopilot 的 clean-room 边界只有原版 `actor.AutoEquip(tool, Forced:false, ForceHeld:true, Silent:false)`：第一次玩家手动 bump 只装备并停止，第二次 bump 让装备后的原版 `DiggingTool`/`Drill`/Combat 处理。没有从 Workshop 源码借用 part、patch 或 command listener，也不自动支持 autoexplore 挖墙。
- 两者同时开启时，`3602041641` 可能在 Qud Autopilot preflight 之前已经给玩家添加 `Digging` 或改变 `PathAsBurrower`，使本功能主动让步；因此共存不能用来验证 Qud Autopilot 的 first-bump AutoEquip。实机矩阵应分别测试：仅 Qud Autopilot、仅 `3602041641`、两者共存，以及关闭/物理移除 Workshop 后保存重载。当前都 `not verified`。

## 明确不照搬

- 给玩家/NPC/物品默认 `RequirePart` 的方案。
- 默认写 `IPlayerSystem` / `IGameSystem`。
- 自动确认交易或跨商人虚拟交易。
- ammo recovery、经验/负重/属性等平衡改动。
- 混合液体合并。
- Steam Deck 特化。

## 当前缺口

1. 自动拾取、拆解、购买、出售规则 UI 仍偏复杂。
2. Trade UI 买/卖和 Zone Trade 需要继续实测。
3. Tidy Pack 按已确认的 zone change / 有效 rest 事件触发，不再采用 pickup 后或每日一次。
4. Auto-dig 稳定回退已实现；需实测“原版自动装备，本次结束；下一次 bump 原版挖掘”及 `3602041641` 单独/共存/卸载边界。
5. Batch 7 原版 message log 降噪已实现，但真实 UI、Workshop `3395456880` 共存和长时性能仍待验证。
