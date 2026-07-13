# Qud Autopilot 活跃测试计划

更新日期：2026-07-13

本文件只保留仍有决策价值的手动/实机矩阵。逐 Batch 的静态结果、失败现场和 harness 数量统一归档在 `ValidationResults.zh-CN.md`；不可变起点见 `ValidationBaseline.zh-CN.md`。

自动探索、拆解和交易尚未完成实机矩阵，不能因为代码已实现或 smoke 无异常而删除。

## 1. 证据语义

- `implemented`：路径存在，不代表行为正确。
- `smoke pass`：一次明确的真实运行没有发现目标故障，不等于覆盖完整矩阵。
- `verified`：记录了游戏 build、mod commit、配置、存档、其他 mod、输入、预期、实际和日志，且完成该 ID 的全部关键场景。
- `known limitation`：限制已复现并公开。
- `deferred`：明确不在当前范围，生产入口必须关闭或不存在。

静态编译和 harness 是每次代码改动的基础门，不替代实机结果。

## 2. 已完成、不再重复维护的手动门

以下结论已取得当前 commit 的真实证据；没有相关代码/资源变更时，不再作为独立人工任务反复测试：

- `manifest_loader_boundary`：`5192084` 只加载 `Scripts`、`XML`，66 个生产脚本编译成功，Tools 未进入游戏编译。
- `harmony_bootstrap_smoke`：Harmony、defined symbol、最终加载顺序、菜单/bootstrap 成功。
- `commands_xml_shape`：两个默认 keyboard bind 使用自闭合元素，真实日志不再出现 `Unexpected EndElement for keyboardBind`。
- `autoget_wrapper_crash_smoke`：新 item-event hook 在真实游戏命中，随后继续运行约 21 分 46 秒并成功保存；旧 by-ref wrapper 的异常指纹全部为零。
- 已退役源码边界：旧 Autoexplore 三方法 patch、pickup 后 Tidy、Protected Storage 活跃 hook、临时 Digging part/ability、液体字段 rollback/process lock、Qud Autopilot 自建 pickup 后拆解 scheduler 均保持不可达。它们由静态回归保护，不再为不存在的旧功能建立 gameplay 矩阵。自动拆解仍可由原版 Took/Autoexplore 链触发。
- 配置迁移的逐字节 backup、SHA/TOCTOU、逐文件故障注入继续由自动 harness 保护；人工发布只需做一次空 Local/升级 Local 的 bootstrap smoke，不重复全部低层故障组合。

任一目标签名、manifest、Commands XML、迁移器或加载目录发生变化时，对应门自动重新打开。

## 3. 当前真实证据摘要

- 真实 66-script load/compile/Harmony：pass。
- autoget item-event hook：至少命中一次；未证明三条 Autoexplore 入口分别覆盖。
- 当前会话旧崩溃指纹、`MODERROR`、Qud Autopilot Warn/Error：0。
- Tidy：18 次真实 zone change、1 次有效 `r` 休息执行；1 次附近敌人安全跳过。尚未覆盖全部 rest/中断/无重放组合。
- Auto Charge：3 次原版 replacement 成功、无 possible-partial；复杂 veto/异常/价值策略仍未验证。
- 自动探索完整行为、拆解、买卖/Zone Trade/商人服务：仍 `not verified`。

完整时间线和日志行证据见 `ValidationResults.zh-CN.md`。

## 4. 自动探索与拾取（必须保留）

### `autoexplore_runtime_paths`

覆盖：

1. 普通 `AutoexploreObjectEvent.Check`；
2. adjacent 选择；
3. `AutogetOnly` / `GetAdjacentAction`；
4. 换 zone 后继续探索；
5. 至少 100 turns，分别测试无候选、允许候选、拒绝候选；
6. 与 Autoexplore+ 或其他修改同一事件/hostile 查询的 mod 单独及共存。

通过条件：

- 不出现 `CheckForAdjacent_Patch`、`GetTypeInfoCount`、`PlatformNotSupportedException`、`RunSegment` 循环或新增异常；
- 每个候选只运行一次最终规则决策；
- 非 `Autoget` 命令、`AllowRetry` 和原版 action-property 预算保持原版语义；
- 停止原因、pre-reload、pre-pickup 和 inventory hint 不重复消费命令。

当前证据：runtime hook smoke pass；入口逐项与 100-turn 行为未完整记录。

### `autoget_vanilla_veto`

覆盖 hidden、异相、`NoAutoget`、玩家刚丢下、不可拿取、fungal vision、不可见/未鉴定边界和另一个 mod 的 capability veto。任何 fresh `CanAutoget=false` 都不能被规则翻转；deny 只清除 `Autoget`，不清除 `Open` 等其他命令。

### `pickup_topology`

Nearby/Zone Pickup 覆盖同格、合法相邻、隔墙、关闭/打开门、绕路、飞行物、目标移动/消失、超重、敌人出现、手动中断和总开关运行中关闭。一次 scheduler callback 最多一个原版耗能动作，退出后无残留 AutoAct/PlayerAvoid 状态；100 个目标时 pathfind 次数不得无界增长。

## 5. 自动拆解（必须保留）

### `disassembly_policy_and_action_matrix`

分别测试原版 `Automatically disassemble scrap` 自动路径，以及 Qud Autopilot 手动 Preview/Run：

- 原版开关 off/on；标准 `Scrap` 无规则也自动入选；配置损坏时标准 Scrap 仍可用、非标准物品 fail closed；
- 非标准物品只有 exact runtime Blueprint 位于 `automation_settings.json` allowlist 才入选；大小写、重复项、添加/逐项移除/清空和从背包选择 blueprint；游戏内不得通过自由文本创建条目，受保护背包物品不能创建条目；
- bits、tier、`MaxHighestBitTier`、高级 `disassemble.json` 广泛/模糊规则及原版 `Treat as Scrap` 都不得扩大候选范围；
- important、QuestItem/任务/特殊、owned、未鉴定、已装备、植入物、自然身体对象；
- 非空液体容器、液体电池、含 ammo/cell/普通 payload 的对象、Count > 1 堆叠、嵌套容器；
- 玩家制作/maker mark、需确认、无 `TinkerItem`、`CanBeDisassembled=false`、不能作为 scrap 的对象；
- 候选在确认后换 holder、合堆、销毁或变为不可拆；
- 原版 energy、`CanDisassemble`/inventory action veto、false、异常和部分完成；
- 与 Sundries、Recoverable Item Mod Bits、Workshop `1440350071` Auto Disassemble Rifles 单独/共存；确认后者 on 时 Desert Rifle 的 runtime Scrap property 生效、off 时恢复 exact Blueprint 要求，并确认 Sundries decoration postfix 对自动与手动 Preview/Run 的收窄一致；
- 总开关/模块关闭、禁用 mod、物理移除后只留下原版拆解结果。

通过条件：自动路径保留原版 `TookEvent/Autoexplore -> WantToDisassemble -> ConsiderScrap -> DisassembleAll`，Qud Autopilot 只替换成员选择；每件至多提交一次原版拆解动作。普通 stale 可跳过，手动批次逐件记录原版接受、拒绝或异常；不手写 bits、Count、能量或销毁。

### `disassembly_exact_rule_migration`

准备旧 `automation_settings.json` 与 `disassemble.json` fixture：当前 profile 中 enabled、`action=disassemble`、只含 `blueprintEquals` 且没有其他 match/bit/tier 约束的规则应一次性导入 exact allowlist。disabled、其他 profile、其他 action、模糊/contains/bits/tier/复合规则必须跳过。两份来源在 `backups/disassembly-policy-v1/` 按 SHA-256 逐字节备份，旧 rule 文件保持原位不改，`migration/disassembly-policy-v1.json` 只在 settings 成功提交后记录完成。完成后从 allowlist 删除某 blueprint 并重启，不能因旧规则仍在而再次导入；损坏 marker、来源漂移、备份失败和写入失败必须 fail closed 且保留可恢复字节。

当前证据：简化 selector、迁移器与原版调用边界已实现；本批次没有重启后的 gameplay 证据，上述矩阵未执行。

## 6. 交易（必须保留）

### `trade_buy_sell_zone_matrix`

覆盖现代/经典 Trade UI：

- buy/sell 规则、简化 whitelist、高级 JSON 与 profile；
- 只选择候选，绝不自动确认 `Offer`；
- 背包、装备、玩家可见嵌套容器、hidden/owned/merchant-side 对象；
- 价格、水量、reserve-water 提示、负重边界和余额变化；
- Zone Trade 的 merchant 列表、商品列表、排序、返回/取消；
- 对话/交易窗口关闭、补货、对象换 holder/销毁、UI refresh；
- 键盘、鼠标、现代/经典输入；
- Shopping List、Zone Loot List、`3395418832`、`3424547553` 等相关 Workshop 单独/共存；
- 禁用/物理移除后不留自定义交易状态。

### `zone_trade_merchant_signal`

使用 vanilla merchant、restocker、modded merchant、Wild Water Merchant、Mehmet、watervine farmer、同伴、玩家拥有生物和普通 Commerce/WillTrade 对象。身份只接受可靠原版 merchant 信号；之后再检查 phase、WillTrade、战斗/着火 readiness，并过滤 hidden inventory。

### `trade_prompt_availability`

总开关/功能开关关闭时与 vanilla 一致；原版已有商品时保留入口，空库存才隐藏，补货后立即恢复；`AllowTradeWithNoInventoryEvent`、player-led、最终 Trader 与 SpeakingWith 不同、异常 fail-open 均需覆盖。不得为了判断空仓调用 `Seen()`。

### `bulk_vendor_services`

现代 TradeScreen 分别测试 Repair all / Recharge all：

- 玩家背包、装备、可见二层容器；排除 hidden、自然身体对象、植入物和商人物品；
- broken/rusted/too-complex、未鉴定、socket/capacitor、Count > 1；
- 水恰好/不足、价格变化、确认取消、逐项 stale/false/异常；
- 每项原版事务、实际支付、UI refresh、部分完成报告；
- 与 `You're Not a Dromad!`、`Bulk Trader Services!` 单独/共存。

当前证据：交易路径已实现并通过静态检查；本节全部保留为实机待测。

## 7. 库存事务

### `charge_transaction`

覆盖普通/堆叠 cell、损坏、锈蚀、EMP、socket 变化、`CanBeSlotted`/replace veto、能量不足和异常。Auto 每回合最多一个，手动 Run 可逐项；以最终 socket、返回值、能量和事件 trace 结算。原版 partial 可保留，mod 不手写回滚。

额外产品检查：当 charge rules 为空时，记录默认策略是否会使用 biodynamic、antimatter 等高价值 cell；这是选择策略问题，不得被“事务成功”掩盖。

### `unload_transaction`

Ammo 覆盖原版 unload false/veto/异常；cell 覆盖 `AttemptRemoveCell` 的事件、能量和 stack。候选快照逐项提交，普通 stale 可跳过，失败首错停批，已完成项保留。

### `safe_stack_transaction`

覆盖同类堆叠、`AllowInventoryStack` veto、`SameAs`、异常和第三方监听。每个 source 最多一次原版 `CheckStack`；必要单位守恒失败时停止并报告，不手写 Count 或回滚原版 partial。

### `liquid_known_safe_transaction`

逐项覆盖固定 18 种普通原版纯液体：

`algae/asphalt/blood/cider/gel/goo/honey/ink/oil/ooze/putrid/salt/sap/slime/sludge/water/wax/wine`。

测试普通/空容器、装备中的容器、嵌套容器（应在 collection 阶段跳过）、reserve（尤其 water）、容量、SafeContainer、important/quest/sealed/functional object、collection veto、一次 `MixWith`、守恒、false/异常/possible-partial 和卸载重载。普通原版 liquid-fueled cell 只能作 target；不能作 source。socketed cell 可以在旧配置请求下出现在 preview，但执行必须跳过，并提示玩家先取下。

危险 `acid/lava/neutronflux/warmstatic`、特殊 `brainbrine/cloning/convalessence/proteangunk/sunslag`、mixed、unknown、新 vanilla、mod-provided 和已知 ID 的同名 replacement 必须在规划前 fail closed，零 `MixWith`，且没有爆炸、glitch、温度或永久效果副作用。

v1 `includeLiquids` 只验证兼容读取，不能缩小或扩大固定 18-ID 边界；`excludeLiquids` 可逐项 opt-out。历史 `acid/lava/other` 与 `neutronflux` / `neutron flux` alias 不能变成可执行或 safe wildcard。配置关闭及每个 safe ID 的 exclude、缺失/损坏配置、preview/run 可执行计划一致性都要覆盖；socketed/functional 对象可作为 skip 说明出现，但不能增加 Preview 的 planned transfer/dram 数。

当前证据：18-ID policy 和事务边界已实现并有静态验证；本批次没有重启后的 gameplay 证据。

## 8. 其他仍开放的矩阵

| 测试 ID | 关键场景 |
|---|---|
| `master_switch_off` | gameplay 命令、Reactive Reload、探索、显示、交易和运行中的 pickup；关闭后与 vanilla baseline 一致，仅保留诊断/恢复入口。 |
| `config_upgrade_smoke` | 空 Local、当前 v3、从 v1/v2 升级、拆解 exact-rule 一次性迁移、无效单文件、权限错误；有效 Local 权威，一个文件失败不封锁其他文件。低层故障注入由 harness 负责。 |
| `wiki_disclosure_boundary` | 已/未鉴定、spoiler off/on、action/伪造 command/final renderer/Structured Preview/nested cell-ammo、现代/经典 UI 和其他 Wiki mod。 |
| `psychometry_activation_gate` | 从 vanilla ability list 主动激活时的 cancel、confused、cooldown、Reality Distortion、空/过难/已知集合、Sundries 共存、recipe save。批量路径必须恰一次原版 Activate；物品 action 必须保持原版单件。 |
| `marker_journal_matrix` | merchant/restocks/trainer/ritual/active quest/quest-giver 正负例；默认 note off、重复观察、GameID 切换、prefix cleanup。 |
| `message_filter_matrix` | Watervine 正常/变体、seen/important/Brain；同/不同 blocker、换 zone/切档；Workshop `3395456880` 单独/共存。 |
| `tidy_event_trigger` | 手动按钮；zone；`r/r+/z` 正常结束和运行至少一回合后的手动取消；威胁/正伤害；Wait/Make Camp；busy AutoAct/开关变化/无重放。已通过的 18 zone + 1 `r` smoke 不替代剩余项。 |
| `autodig_vanilla_fallback` | 两次 bump、槽位/不可卸装备、墙/门/creature、能量/Drill/EMP、敌对确认、AutoMove/AutoAct 负例、Workshop `3602041641` 和卸载。 |
| `logger_hot_path` | 长时文件大小、帧时和分配；自动换电池开启时不得每回合反序列化/物化并进入日志层。当前实机观察到 3295 条重复 charge-rule 日志调用被压缩。 |
| `footprint_loaded_scope` | blueprint、递归库存、当前 zone、loaded systems、journal 前缀；明确报告 unloaded zones 未覆盖。 |

## 9. 三类物理卸载存档

永久维护三类 disposable save：

1. 只使用默认设置；
2. 曾启用 important/location vanilla journal note，并执行清理；
3. 含旧 `QudAutopilot_CommandListener`、旧 Digging 风险或旧外部状态的迁移存档。

每类依次执行：

1. mod 启用时保存；
2. 禁用后加载、行动、换 zone、保存、重载；
3. 物理移除后重复；
4. 回访多个曾加载的旧 zone；
5. 重装后再次加载。

记录缺失类型、vanilla journal 残留、意外 Dig ability、物品/配方/装备等正常 vanilla 永久结果和 `Player.log`。有限 footprint scan 不能替代此矩阵。

## 10. 记录格式

```text
测试 ID：
日期和时区：
游戏 build / Unity：
mod commit：
测试存档类型：
启用的其他 mod：
配置 snapshot / 文件 hash：
角色、zone、对象 blueprint：
操作与输入：
预期：
实际：
日志位置：
结果：pass / fail / blocked / needs retest / note only
备注：
```

游戏内 helper 只把观察写入外部 `Local/QudAutopilot/validation/test_matrix.json`。JSON 中的 `pass` 不会自动修改文档状态。
