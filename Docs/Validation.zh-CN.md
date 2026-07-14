# Qud Autopilot 状态、验证与路线

更新日期：2026-07-14

本文件统一维护当前状态、真实证据、活跃实机矩阵、已知限制和后续路线。历史计划、逐 Batch 流水账和旧机器快照由 git 保存，不再作为现行文档。

## 1. 证据语义

- `implemented`：当前源码中存在，不代表能编译或行为正确。
- `static pass`：通过编译/自动检查，不代表游戏对象、UI 或其他 Mod 已验证。
- `smoke pass`：一次有明确范围的真实运行通过。
- `verified`：记录游戏 build、mod commit、配置、存档、其他 Mod、输入、预期、实际和日志，并完成该测试 ID 的关键场景。
- `known limitation`：限制有证据或明确复现方向。
- `deferred`：明确不在当前产品范围。

旧日志、旧 DLL 和旧测试结果不能自动转移给新源码。静态 pass 也不能替代真实对象、UI、veto、partial、其他 Mod 和物理卸载测试。

## 2. 当前状态

| 层级 | 状态 |
|---|---|
| 当前提交 | `main` / `b5c1cdf`，领先 `origin/main` 4 个提交。 |
| 已提交静态基线 | 拆解简化与 18-ID 液体候选：66 scripts warnings-as-errors，645/645。 |
| 最后真实 loader/runtime 基线 | `5192084`：compile、Harmony、Commands、bootstrap 与 autoget item-event hook smoke。 |
| 当前工作区候选 | Tidy 三按钮/rest-only、Auto Charge rule/profile cache、原版派系声望快捷入口；未提交、未编译、未实机。 |
| 最新日志 | 来自修改前旧 DLL，只能证明旧实现会话。 |

当前工作区候选的产品语义：

- Tidy 子菜单只有 `Auto tidy after rest`、`Run tidy pack`、`Back`；zone change 和 pickup 均不触发。
- Auto Charge cache 只减少规则/profile/settings 重复读取、物化和日志，不改变 cell 选择、动作数、能量、veto 或 partial。
- `View all faction reputations` 直接打开原版只读页面，Master switch 关闭时仍可使用。

## 3. 已有证据

### 3.1 最后真实 loader/runtime 基线

环境：Caves of Qud `Assembly-CSharp 2.0.211.50`，Unity `6000.0.77f1`，commit `5192084`。

- 游戏只加载 `Scripts` 与 `XML`；66 个生产脚本 compile、Harmony、Commands XML 和 bootstrap 成功。
- 新 value-parameter autoget item-event hook 至少命中一次，此后继续约 21 分 46 秒并成功保存。
- 该会话中 `CheckForAdjacent_Patch`、`GetTypeInfoCount`、`PlatformNotSupportedException`、`RunSegment`、`MODERROR` 和 Qud Autopilot Warn/Error 均为 0。
- 这只关闭 loader/runtime crash smoke，不证明三条 Autoexplore 入口或完整行为矩阵。

### 3.2 已提交静态基线

`b5c1cdf` 前的拆解简化、一次性 exact-rule 迁移和 18-ID 液体策略：

- 66 个 `Scripts/*.cs` 使用当前游戏 Managed assemblies 与 warnings-as-errors 编译成功；输出只写临时目录。
- 自动结果合计 **645/645**：Batch 3 30、4B-0 50、4B-1 71、Charge 33、Liquid 52、Safe Stack/Unload 34、4B-3 72、Disassembly Migration 19、Batch 5 50、6 66、7 56、8 59、8A 53。
- 该批次没有重启后的 gameplay 证据，不能继承旧 Tidy 或其他功能的实机结果。

### 3.3 2026-07-14 旧 DLL 日志审计

- Qud Autopilot：精确 `Warn=1`、`Error=0`；无 Qud Autopilot 异常调用栈、`MODERROR` 或旧 Harmony 崩溃指纹。
- Unload 计划 13 项，提交 8 次原版动作，确认弹出 7 个 cell；第 8 次原版返回 true 后 container invalid，最低后置观察无法成立，因此标记 possible-partial、停止剩余项、不重试、不手写回滚。
- 稍后 `Player.log` 出现把 graveyard `Linear Cannon` 加回背包的错误和 `PickGameObjectLine.OnEndDrag` 越界。没有 Qud Autopilot 栈，不能确认归因；同类对象和时间关系使其成为定向复现项。
- Auto Charge 至少进入 2,587 次重复空 `charge.json` 日志调用，证明旧热路径真实存在。
- DLL 时间及符号均早于当前 Tidy/cache/faction 源码，因此以上不能验证当前工作区候选。
- Galaxy SDK 初始化、Hypertractor suppression 诊断以及退出阶段 ThreadAbort/PlatformService NRE 不属于 Qud Autopilot。

## 4. 模块状态与下一门

| 模块 | 当前状态 | 下一门 |
|---|---|---|
| Loader / Harmony / Commands | 旧基线 `smoke pass` | 当前候选完整重启后的 compile/load smoke。 |
| 配置与迁移 | `implemented` | 空 Local、真实升级 Local、损坏单文件。 |
| Autoget / Pickup | runtime hook `smoke pass` | 三入口、veto、topology/energy/100 targets。 |
| Disassembly | 简化策略 `static pass` | 原版开关、标准 Scrap、exact Blueprint、迁移和动作矩阵。 |
| Buy / Sell / Zone Trade | `implemented` | 现代/经典 UI、价格/水/负重、stale/refresh、共存。 |
| Vendor Repair / Recharge | `implemented`，默认关闭 | 价格、Count、partial、取消、共存。 |
| Reload / Charge | 基础 replacement 有旧观察；cache `implemented` | cache 失效/性能，以及 veto、能量、事件、partial。 |
| Unload | `implemented`；失效容器边缘待复现 | duplicate/stack、对象失效、inventory drag/refresh、停止语义。 |
| Liquid / Safe Stack / Tidy | 18-ID `static pass`；rest-only `implemented` | 三按钮、手动/rest、zone 负例、液体与 partial。 |
| Faction / Wiki / Psychometry | `implemented` | 原版页面/返回、modern/classic、spoiler/RD/recipe/共存。 |
| Markers / Journal / Messages | `implemented` | 信号、跨 GameID、cleanup、UI、长时与共存。 |
| Autoexplore / Auto-dig | crash hotfix `smoke pass`；two-bump `implemented` | 路径、装备/能量/Drill、共存。 |
| Physical uninstall | `not verified` | 三类 disable/remove/reinstall save。 |

## 5. 活跃实机矩阵

### `candidate_smoke_2026_07_14`

- 完全退出后启动，确认 production compile、Harmony、Commands 和主菜单无错误。
- Tidy 菜单恰好三个按钮；手动 Run 可用；`r/r+/z` 有效休息触发一次；真实 zone change 必须零触发。
- 休息零回合取消、Wait、Wait N、Make Camp、威胁、正伤害、busy AutoAct、toggle off/on 均不得延迟误跑。
- 派系入口在 Master switch on/off 均打开原版页面；可见本体/Mod 派系、数值、排序/搜索和返回正常；隐藏派系不披露；打开/关闭不改声望、journal、save 或 Local state。
- Auto Charge warm turns 不反复物化或记录 rules；规则内容 SHA、profile、settings generation、Initialize/check config 和显式 reload 各正确失效一次；动作语义不变。

### `autoexplore_runtime_paths`

- 普通、adjacent、`AutogetOnly/GetAdjacentAction`、换区、无/允许/拒绝候选和至少 100 turns。
- Fresh vanilla/其他 Mod `CanAutoget=false` 永远优先；deny 只清除 Autoget，不影响其他 command。
- 不出现旧 by-ref/RunSegment 指纹；候选只做一次最终决策，stop reason、prep reload/pickup/hint 不重复消费。

### `pickup_topology`

- 同格、相邻、隔墙、门、绕路、飞行物、目标移动/消失、超重、敌人、手动中断和运行中关闭。
- 每个 callback 最多一个原版耗能动作；退出后没有残留 AutoAct/PlayerAvoid；大量目标的 pathfind 有界。

### `disassembly_policy_and_action_matrix`

- 原版自动 Scrap 开关 off/on；标准 runtime Scrap 无规则；非标准物品只接受 exact Blueprint。
- 游戏内只从直接背包中的合格物品添加，不能自由文本新增；逐项删除/清空；外部 JSON 也不能绕过硬保护。
- important/任务/owned/未鉴定/装备/植入/含液体、ammo、cell、payload/堆叠/嵌套/玩家制作/需确认/不可拆均跳过。
- 确认后 stale/换 holder/合堆/销毁、原版 energy/veto/false/异常/partial，以及 Sundries、Recoverable Item Mod Bits、`1440350071` 共存。
- 一次性迁移覆盖 exact-only 正例和 disabled/其他 profile/action/模糊/复合规则负例；backup、SHA drift、写入失败必须 fail closed，玩家删除条目后不得再次导入。

### `trade_buy_sell_zone_matrix`

- 现代/经典 Trade UI、buy/sell/Zone Trade、价格、水、reserve 提示、负重、余额、补货、stale、refresh、键鼠和取消。
- 只选择候选，绝不确认 Offer；商人身份只接受可靠 vanilla signal。
- 空交易入口、Repair all/Recharge all 的价格、Count、支付、partial 和玩家可见持有树。
- Shopping List、Zone Loot List、`3395418832`、`3424547553` 及相关 Workshop 单独/共存。

### `charge_transaction_and_cache`

- 普通/堆叠 cell、损坏、锈蚀、EMP、socket 漂移、兼容性/veto、能量不足、异常和原版 partial。
- Auto 每回合最多一个原版 action；手动逐项；最终按 live socket、返回值、能量和事件 trace 结算。
- 空/非空规则均命中 cache；path、schema kind、content SHA、profile、settings generation 参与身份；无效配置不能复用旧有效结果。
- 不做高价值 cell 保护测试；该策略已明确不进入产品范围。

### `unload_transaction_and_invalid_container`

- Ammo 完整原版 unload false/veto/异常；cell 的 `AttemptRemoveCell` 事件、能量、stack 和 holder 变化。
- 候选快照逐项提交；普通 stale 跳过，失败首错停批，已完成项保留。
- 定向准备多个同 Blueprint、不同 cell/空槽且可能在卸载后合堆的武器，执行 Unload 后观察原对象 invalid/graveyard、替代 stack、背包 UI refresh、drag/end-drag 和剩余候选。
- 记录原版返回值、最小后置观察、能量、cell 最终 holder、对象 ID、UI 是否持有陈旧行；在没有 Qud Autopilot 栈时不预设归因。

### `safe_stack_and_liquid_transactions`

- CheckStack 的 `AllowInventoryStack`、`SameAs`、异常、第三方监听、单位守恒和原版 partial。
- 逐项覆盖 18 种普通原版纯液体：`algae/asphalt/blood/cider/gel/goo/honey/ink/oil/ooze/putrid/salt/sap/slime/sludge/water/wax/wine`。
- 普通/空/装备/嵌套容器、reserve、容量、SafeContainer、important/quest/sealed/functional object、veto、守恒、false/异常/卸载重载。
- 松脱原版 liquid cell 只作 target；socketed/functional 只显示 skip，不增加 Preview planned transfer。
- `acid/lava/neutronflux/warmstatic`、五种特殊液体、mixed、unknown、新 vanilla、Mod 和同-ID replacement 必须规划前零执行。

### `information_and_explore`

- Local Wiki 的已/未鉴定、spoiler、伪造 command、final renderer、nested object、现代/经典 UI 和其他 Wiki Mod。
- Mass Psychometry 的 cancel、confused、cooldown、Reality Distortion、集合变化、Sundries 共存和 recipe save。
- markers/journal 的可靠信号、默认 note off、跨 GameID、prefix cleanup；Watervine/blocked-path 与 `3395456880` 共存。
- Auto-dig 两次 bump、槽位、墙/门/creature、能量/Drill/EMP、AutoMove/AutoAct 负例和 `3602041641` 共存/卸载。

### `physical_uninstall`

维护三个 disposable save：默认设置；曾启用并清理两类 vanilla journal note；含旧 listener/Local Wiki/Digging 风险。每类完成启用保存、禁用加载/行动/换区/保存/重载、物理移除后重复、回访旧 zone、重装再加载。Loaded-scope footprint scan 不能替代该矩阵。

## 6. 兼容边界

| Mod / ID | 必须保持的边界 |
|---|---|
| Sundries | Mass Psychometry 启用时避免双 command；关闭时让步。拆解 postfix 可继续收窄。 |
| Auto Disassemble Rifles `1440350071` | 其 runtime Scrap XML 可使对象进入标准 Scrap；关闭后恢复 exact Blueprint 要求。 |
| `3395418832` / `3424547553` | 对应交易入口/批量服务存在时让步，避免重复 UI 和双执行。 |
| `3395456880` | 其全局 `Terse` 可能先隐藏 pass-by；验证本 Mod 过滤时先关闭对应选项。 |
| Auto Digging Tool `3602041641` | 它修改 player part/pathability；必须分别测试单独、共存、关闭和卸载，不能用共存证明本 Mod two-bump。 |

## 7. 已知限制与历史故障

- 原版 Replace Cell 可能先拆下旧 cell、安装失败后仍报告成功；本 Mod 按最终 socket 停止，不手写恢复。详见 `UpstreamEnergyCellReplacementBugReport.md`。
- 原版 CheckStack 可在来源销毁 veto 前先增加目标 Count；本 Mod 只观察守恒并停止。
- Cell Unload 的无 UI API 事件面小于完整 Replace Cell。
- footprint audit 不覆盖 unloaded zones。
- 历史 loader 根目录扫描曾把 Tools/obj 纳入游戏编译；现由 manifest `Scripts`/`XML` 边界保护。
- 历史 by-ref Autoexplore wrapper 曾在 Mono/Rosetta 触发大量 `GetTypeInfoCount` 异常；现已删除该 patch 形状。
- 2026-07-11 Batch 0 起点为 `76dea33`；旧个人规则 SHA 和机器状态只用于历史迁移审计，不代表当前行为正确，需要时从 git 恢复。

## 8. 后续路线

1. 先完成当前候选的 compile/load 与定向 smoke。
2. 定向复现 Unload 失效容器/UI drag 边缘，再决定是否改事务或只刷新 UI。
3. 下一项产品功能优先做只读 `Explain this item`：显示命中的 pickup/buy/sell/disassembly/unload 规则、安全层和最终跳过原因。
4. 只有新日志仍证明有成本时，才优化 Auto Charge 单次计划内 socket 过滤/charge-percent 计算；不建立跨回合 GameObject 安全缓存。
5. Tidy 零变化报告压成单行属于低优先级维护项。

明确不做：高价值 cell 保护、自动战斗、ammo recovery、混合液体合并、自动确认交易、网络 Wiki、默认 journal 写入、Steam Deck 特化、faction reputation/全局 hostility 修改、全 Blueprint 实例化模拟和 QudTweaker appearance。

## 9. 发布门与记录格式

发布候选至少要求当前游戏 build 的 production compile/Harmony/Commands 成功；受影响测试 ID 有真实记录；三类物理卸载存档通过；默认不写自定义存档类型；坏配置不放宽破坏性动作；现行文档互相一致。

```text
测试 ID：
日期和时区：
游戏 build / Unity：
mod commit：
测试存档类型：
启用的其他 Mod：
配置 snapshot / 文件 hash：
角色、zone、对象 Blueprint：
操作与输入：
预期：
实际：
日志位置：
结果：pass / fail / blocked / needs retest / note only
备注：
```

游戏内 helper 只把人工观察写入 `Local/QudAutopilot/validation/test_matrix.json`，不会自动把本文件中的状态改成 verified。
