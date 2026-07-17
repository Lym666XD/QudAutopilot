# Qud Autopilot 使用说明

更新日期：2026-07-16

## 快速开始

1. 在 Key Mapping 里绑定主入口：
   - `QudAutopilot_OpenMenu`
   - 分类：`Mod: Qud Autopilot`
2. 打开主菜单，先运行：
   - `Initialize/check config`
   - `Show config/log paths`
   - `Show status`
3. 需要交易界面内一键选择待售物时，可额外绑定：
   - `QudAutopilot_RunSell`
   - 只在 Trade UI 中选择候选，不自动确认交易。

大部分功能都在主菜单里，不再建议绑定大量独立 keybind。

Options 只保留总开关、安全、日志/诊断、两个原版消息过滤和扫描范围等 10 个全局项；拾取、拆解、装备维护、Wiki、notes 和探索行为由主菜单写入外部 `automation_settings.json`。总开关关闭时，自动化和 gameplay patch 必须停止；状态、配置、诊断、note 清理和卸载准备仍可使用。

0.1.0 的 fresh install 采用保守默认值：原版 autoget hook、液体容器自动拾取、空枪自动装弹、Mass Psychometry 批量提示、Auto-dig、远处 hostile 忽略和全部 Autoexplore prep 都默认关闭。Auto Charge、休息后 Tidy、journal note、交易入口过滤及批量商人服务也默认关闭；只读 Local Wiki、显示 markers、cooking hints 和 stop-reason 提示可以默认开启。升级用户已有的有效 Local 设置不会被这些新默认值覆盖。

## 菜单分组

- `Status / config`：状态、路径、profile、设置。
- `Pickup / zone loot`：附近拾取、区域拾取、区域战利品浏览、拾取规则。
- `Disassembly`：原版自动拆 Scrap 开关、exact blueprint allowlist、preview/run。
- `Trade / buy / sell`：出售/购买候选、Zone Trade、交易规则。
- `Equipment maintenance`：装弹、换 cell、分别弹出弹药或电池，以及从 ability list 激活时的 Mass Psychometry prompt。菜单会明确提示：弹出动作不会清空、倾倒或转移物品内液体。
- `Tidy pack`：液体集中 + Safe Stack。
- `Information / wiki`：本地 XML 面板、物品 action、importance markers。
- `Explore`：autoexplore prep、远处 hostile 忽略、手动 bump Auto-dig assistance 开关。
- `Notes / safety`：journal note、安全报告、带确认的 `Prepare uninstall`。

0.1.0 不向普通玩家显示 test matrix、debug dump、inventory facts、独立 footprint audit、clear-log 或旧的混合 `Run unload all`。弹药和电池改为两个独立、执行前确认的玩家入口；验证矩阵保留在文档中人工执行，不再占用游戏菜单。

## 配置和日志

重要路径：

- 规则：`Local/QudAutopilot/rules/*.json`
- 菜单状态：`Local/QudAutopilot/state/*.json`
- 按存档隔离的索引：`Local/QudAutopilot/state/<GameID>/*.json`
- 日志：`Local/QudAutopilot/logs/QudAutopilot.log`

`Local` 是 Caves of Qud 的本地数据目录，由 `DataManager.LocalPath("QudAutopilot")` 在游戏初始化后解析。主菜单的 `Show config/log paths` 会显示本机绝对路径。mod 目录的 `Config/README.zh-CN.md` 只是只读位置说明。

JSON 写错时，对应模块会标记 `safe-paused`，不会自动换成更宽的默认配置或 LKG 后继续执行。写入使用同目录临时文件、原子替换和备份；LKG 只能由玩家明确恢复。如果 primary 已成功但 LKG 刷新失败，保存仍按 primary 的真实提交结果报告，并在日志中留下 warning。

Settings 按完整文件 generation 缓存：一次动作只使用一份已经严格验证的固定 snapshot；菜单编辑先修改深拷贝，保存前检查来源 SHA，外部文件已变化时拒绝覆盖。通常下一次动作会按路径、大小和修改时间发现 JSON 变化；如果外部工具刻意保留了相同大小和修改时间，请运行 `Initialize/check config` 显式 reload，而不是重启游戏。稳定的无效配置也会保持 `safe-paused`，修复文件或显式 reload 后才发布新 generation。

旧版本升级现在按文件独立处理。严格有效的 Local 文件永远优先，不会因 mod 目录里的旧文件、报告或 completion marker 异常而被覆盖；严格无效的 Local 文件也会保留原字节，但只暂停这个文件对应的模块，不封锁其他默认配置。当前迁移证据写在 `Local/QudAutopilot/migration/v2/`，旧 `migration/v1/` 报告和旧备份只读保留。

若出现 ambiguous 文件，先看 Status / config 里的 `Review/approve pending legacy migration`。只有来源和逐字节备份都已验证、v2 JSON 与 Markdown 审阅报告都成功保存并能重新读回的文件才会进入本次批准集合；确认只绑定报告中的当前集合和 SHA-256。来源、备份或集合随后变化时必须重新审阅，目标冲突或无效 Local 都不会被覆盖。Completion marker 只是诊断记录，丢失或损坏不会让有效 Local 失效。

`automation_settings.json` 当前 schema 是 v3。v1/v2 升级前会按来源版本和 SHA-256 保存逐字节精确备份，备份后再次核对来源 SHA，再经正常的 strict validation、来源冲突检查和原子 writer 保存 v3。旧版 prepared/completed schema 报告只读保留，不再决定设置是否可用。升级只增加三个交易设置，默认分别为 `false / false / true`：

- `hideEmptyTradeConversationOption=false`
- `bulkVendorServices=false`
- `confirmBulkVendorServicesPrice=true`

历史上三个隐藏 Options（autoget hook、pickup 后拆解、scrap-key 标准化）现在只在每次启动进程中做一次 best-effort 只读诊断；它们不会覆盖 `automation_settings.json`，也不会阻止功能运行。

拆解策略第一次升级时另有一个一次性兼容桥：它会先把 `automation_settings.json` 和旧 `rules/disassemble.json` 逐字节保存到 `backups/disassembly-policy-v1/` 的 SHA-256 命名文件，再只导入当前 profile 中 enabled、`action=disassemble`、且纯粹由 `blueprintEquals` 构成的规则。旧 rule 文件不会被改写；模糊、contains、bits、tier 或复合规则不会导入。成功提交后写 `migration/disassembly-policy-v1.json`，因此玩家日后主动从 allowlist 删除某 blueprint，不会在重启时从旧文件重复加回。人工回滚导入结果时应恢复内容寻址的 settings 备份并保留有效 marker；删除 marker 的含义是要求下次加载重新执行迁移。

## 日志与原版消息降噪

Beta 阶段保留日志开关，并让 `Write debug log entries` 与 `Mirror log entries to Player.log` 在 fresh install 默认开启，因为 Autoget 和交易尚未完成实机矩阵。前者保留诊断细节，后者把同一日志镜像到 `Player.log`；需要减少日志时可以分别关闭，不影响安全检查或功能开关。

下面三个降噪/原版消息 Options 彼此独立：

- `Reduce repeated log lines`：只折叠 `Local/QudAutopilot/logs/QudAutopilot.log` / Qud Autopilot 自己的短 Info/Debug 重复行，默认开启。它不再修改原版 `Terse`，不决定下面两类原版消息。Warn、Error、exception、force、多行或过长报告不折叠。
- 外部日志单文件达到约 4 MiB 后自动轮转，保留 `QudAutopilot.log.1` 到 `.3`。轮转失败不会吞掉当前诊断；Mod 会继续尝试写 active log，并向 Player.log 输出警告。
- `Hide routine watervine pass-by messages`：默认关闭。开启后只在原版 `Physics.SkipInPassingBy` 的单对象决策中忽略 blueprint 精确等于 `Watervine`、没有 runtime `SeenMessage`、不被原版 `IsImportant()` 视为重要（包括 QuestItem/Storied/玩家 mark）且没有 `Brain` 的普通对象。任一检查异常都 fail-open。`Gnawed Watervine`、Chiliad/Bloody 等异常或任务可能有意义的变体仍保留在原版 “You pass by ...” 列表。
- `Reduce repeated blocked-path messages`：默认关闭。它只替换普通地面移动中唯一的 “The way is blocked by ...” 显示调用。第一行始终显示；之后只在同 GameID、同 zone、同一玩家对象、同一 blocker 对象、完全相同文本，且距离最后一条实际显示的该行不超过 3 个 turn 时折叠。被折叠的尝试不刷新窗口，所以持续撞同一堵墙仍会稀疏提醒。不同物体即使文字一样也不折叠；碰撞、world map、战斗、危险和其他文本不受影响。

两个原版消息开关都服从 Qud Autopilot 总开关；Options 读取失败或当前游戏 IL 锚点不唯一时 fail-open，保留原版消息。Blocked-path patch 的 thread-local blocker/mover 上下文由 Harmony finalizer 在正常或异常退出时恢复，不切换全局 `Terse`。

如果同时启用 Workshop `3395456880`（`You Pass by.. Nothing!`），它自己的 `Hide 'You pass by ..' messages` 选项默认为 Yes，会通过全局 `Terse` 隐藏整类 pass-by 消息。要单独测试 Qud Autopilot 的精确 Watervine 过滤，必须先关闭该 Workshop 选项。

这些过滤器仍属于 Beta 功能；与其他消息过滤 Mod 共存时，请分别开关并观察原版消息是否仍可恢复。

## 规则怎么用

玩家真正需要设置规则的系统只有三类，但拆解已经采用独立的窄规则：

- 自动拾取 / 区域拾取
- 自动拆解：只设置 exact runtime Blueprint；标准 Scrap 不需要规则
- 自动购买 / 自动出售

拾取和交易的简化规则在菜单里可使用：

- `blueprint`
- `bits`
- `tier`

非空字段之间是 AND，同一字段多个值是 OR。只填 tier 会非常宽，测试时不建议单独使用。这些 bits/tier 语义不再适用于拆解。

高级规则在：

- `Local/QudAutopilot/rules/autoget.json`
- `Local/QudAutopilot/rules/sell.json`
- `Local/QudAutopilot/rules/buy.json`

旧 `rules/disassemble.json` 只保留迁移/恢复证据；运行时不会继续把它当作拆解候选规则。

高级字段、action 名称与默认安全说明以随 Mod 发布的 JSON 模板及游戏内 Preview 为准。

## 常用模块

### 自动拾取

可执行：

- `Preview nearby pickup`
- `Run nearby pickup`
- `Preview zone pickup`
- `Run zone pickup`
- `Browse/sort zone loot`

默认跳过：

- owned 物品
- important/任务物
- 容器内物品
- 生物
- stasis/temporary
- 玩家刚丢下的物品
- 超重后不允许拾取的物品

`PickupPlayerDropped` 只会放开玩家主动运行并确认的 Nearby/Zone Pickup；它不会改变原版 autoget 对刚丢下物品的 veto。建议只在精确规则下开启。

Nearby 与 Zone Pickup 都是逐回合动作：每个调度回调最多拿一堆、移动一步或打开一扇门。相邻拾取会先走原版可交互 topology 判定；区域拾取不会自动挖墙，也不会在一次回调里既拾取又移动。敌人出现、总开关关闭、配置失效或玩家取消时会结束并清理本次路径状态。

### 自动拆解

菜单直接控制原版 `Automatically disassemble scrap` 开关，并提供：

- `Manage/remove exact blueprint allowlist`
- `Add exact blueprint from inventory item`
- `Preview disassembly`
- `Run disassembly`

新增菜单不会再显示已存在于 allowlist 的 Blueprint。每次保存设置时，拆解 Blueprint 清单都会按不区分大小写的降序排列，因此游戏内管理页与 `automation_settings.json` 保持相同、稳定且便于阅读的顺序。

自动触发仍走原版 `TookEvent/Autoexplore -> WantToDisassemble -> ConsiderScrap -> DisassembleAll`。原版开关是自动路径的唯一总开关：所有带标准 Scrap tag/property 的物品无需设置；其他物品只有 runtime `Blueprint` 与 external `automation_settings.json` allowlist 精确匹配时才允许。旧 bits/tier/`MaxHighestBitTier`、高级 `disassemble.json` 和原版 `Treat as Scrap` 标记都不会扩大这个范围。

游戏内菜单不再接受任意 Blueprint 文本。新条目只能从玩家直接背包中的当前合格物品加入；important、任务、特殊、owned、未鉴定、装备、含内容物或其他硬保护对象不能借此建立规则。管理页只负责逐项移除或清空已有条目。外部 JSON 即使被手工写入受保护 Blueprint，运行时硬保护仍优先并拒绝拆解。

这里读取的是所有 XML merge 完成后的 runtime Scrap tag/property。比如 Workshop `1440350071` Auto Disassemble Rifles 会显式把 Desert Rifle 标成 Scrap；启用它时步枪无需 Qud Autopilot allowlist，禁用它后才恢复为需要 exact Blueprint。这不是 Qud Autopilot 的名称猜测。Sundries 等 Mod 对 `ConsiderScrap` 的 postfix 仍可继续阻止其装饰物；同一收窄结果也用于 Preview、Run、背包顾问与蓝图模拟。

无论标准 Scrap 还是 allowlist 物品，以下条件都是不可覆盖的硬跳过：

- 装备/植入物
- important、任务物、特殊物品、owned 物品
- 未鉴定物品
- 非空液体容器或含 ammo/cell/其他 payload 的对象
- 不可拆解物
- 玩家制作/带 maker 标记物品
- 原版要求再次确认的物品

Qud Autopilot 不再建立自己的 pickup 后同步批量链或 scheduler；原版开关开启时，拾取后的自动拆解由上述原版链自行决定。手动 Preview/Run 使用同一个 selector，Run 提交前会再次确认物品仍在玩家直接背包且仍符合硬保护。

### 自动交易

Trade UI 中：

- `Preview vendor junk`
- `Select vendor junk`
- `Preview buy candidates`
- `Select buy candidates`

Zone 中：

- `Browse Qud Autopilot zone trade`

交易模块只选择候选，不自动确认 `Offer`。成交前玩家必须自己看 totals 和水量。

Trade / buy / sell 菜单另有三个 v3 开关：

- `Hide empty trade conversation option` 默认关闭。打开后，只会把“玩家与非队友商人之间、原版本来判定为可交易、但商人没有任何逐项通过原版 `ValidForTrade` 的物品”的对话交易入口收紧为不可用。探测不会标记物品为已见、不会建立交易列表，也不会改变原版已经给出的 `false`；检测异常时 fail-open，保留原版入口。若启用了 Workshop `3395418832`（You're Not a Dromad），Qud Autopilot 主动让步，不再重复过滤。
- `Bulk vendor Repair all / Recharge all (modern Trade UI)` 默认关闭。打开后，只在现代 TradeScreen 的 screen-wide hotkey/menu bar 添加批量维修/充能动作；命令不再抢占默认键，需要时由玩家在控制映射的 Trade layer 自行绑定。旧交易界面和普通物品 context menu 不增加入口。鼠标/手柄选择路径仍列入实机矩阵，不在静态阶段声称已验证。若启用了 Workshop `3424547553` 的同类功能，Qud Autopilot 主动让步。
- `Confirm bulk vendor estimated total` 默认打开。它控制执行批量服务前是否再次确认预览的估算总价；关闭它不会跳过逐项重新验证。

批量服务只遍历玩家可见的持有树，包括直接背包、装备以及可见容器内物品，并去重和限制遍历深度/对象数。隐藏 inventory 对象、自然身体对象、已植入义体和不再由玩家持有的对象会跳过；稀有液体从候选和实现范围内完全排除，不作估价、收费或转换。

先运行 preview 查看候选数和估算总价，再决定是否提交。执行时每件都重新验证商人、对象、原版维修/充能能力和价格，并沿原版相同的扣水、商人收水、维修事件、充能和堆叠顺序逐项提交；这不是整批原子事务，前面已经完成的原版维修/充能不会因后续失败而回滚。水量不足会在下一项提交前停止；未知异常会立即停批并报告完成、跳过、失败、实际费用及是否可能部分完成。

价格、余额不足、异常中断、交易 UI 刷新和两个 Workshop mod 的共存仍待实机验证；交易矩阵不能因源码已实现而删减。

### 装备维护

- 空枪射击可触发反应式 reload。
- Charge preview 仍会列出缺失/空/临界低电量设备和候选 cell。
- `Run charge maintenance once` 会按一次规划逐项提交；后台 Auto Charge 仍每回合最多一个原版 Replace Cell action。mod 不预拆 cell stack、不直接写 socket，也不额外消耗能量；最终 socket 必须装入有效、兼容且不是旧 cell 的 replacement 才计为完成。
- 原版本体的 replacement 不是强原子事务：极端 veto/异常可能已经拆下旧 cell 却没有装入新 cell。遇到这种情况，Qud Autopilot 会停止并写明最终状态，不自动重试或手写复原。
- 低电量阈值和“更换后至少增加多少百分点”可在 Equipment maintenance 菜单设置，范围 0–100%。
- `Eject ammunition...` 与 `Eject power cells...` 是两个独立入口；每次先建立候选预览并要求 Yes/No 确认，不再提供会同时处理两类内容的 `Run unload all`。
- **这两个动作绝不清空物品内液体。** 目标物本身、弹药、电池或其可见嵌套内容只要带有任意非空 `LiquidVolume`，整件目标就硬跳过；包括 neutron flux、lava、acid、未知或 Mod 液体。外部 `unload.json` 不能绕过该边界。
- 装备中的目标默认跳过，只有 `unload_equipped_container` 规则明确允许才处理。每个接受的候选最多提交一次对应原版动作：弹药走 `UnloadMagazineAmmo`，电池走 `EnergyCellSocket.AttemptRemoveCell`；不会调用液体倾倒/转移动作。
- 弹药路径若发现直接背包已有同 Blueprint 的空 loader peer，会因潜在容器合堆/对象失效而保守跳过。电池路径不会使用这个容器 peer 限制：当前原版 `AttemptRemoveCell(CheckStack:true)` 只对弹出的 cell 执行 `CheckStack()`，不会 stack-check artifact 容器。每次动作前仍会重新核对液体、holder 和规则；原版 false、异常或最低后置状态不成立时立即停止，已完成结果不回滚并报告可能部分完成。
- 当前上述行为已有当前 DLL warnings-as-errors 编译与针对性 harness 静态证据；Magnetic Bottle/neutron flux、重复容器、现代背包刷新/drag 和事件/能量仍需真实游戏 smoke，不能称为 `verified`。

### Tidy Pack

Tidy Pack 子菜单固定只有三个按钮：

1. `Auto tidy after rest`：默认关闭的自动开关；
2. `Run tidy pack`：立即手动执行，不受自动开关影响；
3. `Back`。

每次实际运行：

1. 只整理固定的 18 种普通原版纯液体：`algae`、`asphalt`、`blood`、`cider`、`gel`、`goo`、`honey`、`ink`、`oil`、`ooze`、`putrid`、`salt`、`sap`、`slime`、`sludge`、`water`、`wax`、`wine`。
2. 每笔 known-safe liquid transfer 只提交一次原版 `MixWith`，并观察必要体积、组成、持有关系和容器资格。普通原版容器可作 source/target；松脱的原版 liquid-fueled cell 只作 target，绝不作 source。socketed cell 和功能性/自定义 liquid 对象不执行。
3. 液体失败会首错停批并报告可能半提交，不手写恢复或锁死后续运行。Safe Stack 完全排除液体对象，因此仍会独立运行并单独报告。

扫描范围只包含玩家直接背包与按配置允许的装备；放在其他容器内部的嵌套液体容器不进入 Preview 或 Run。这样 Preview 不会规划一个执行阶段因 holder 不直接而必然拒绝的事务。

危险液体 `acid/lava/neutronflux/warmstatic`，特殊液体 `brainbrine/cloning/convalessence/proteangunk/sunslag`，以及 mixed、未知、新增、mod-provided 或用已知 ID 替换原版 definition 的液体，都会在规划前直接跳过，不能通过 JSON include 放开。

`liquids.json` 仍按 v1 schema 读取。`includeLiquids` 仅为兼容旧文件而保留，不再决定固定 18-ID 范围；`excludeLiquids` 可以让玩家逐项关闭其中的安全液体。`reserveDrams` 继续生效，发布默认保留 64 drams water。旧 `includeSocketedCells=true` 最多让 socketed cell 作为 skip 说明出现在 preview；它不会进入 transfer 计划，执行仍会跳过并提示先取下。

液体 preview 会标明仅预览/仅目标的容器。Safe Stack 会跳过 data disk、未识别 artifact、液体容器、普通容器、有 cell 的物品；它不直接改 stack Count。

当前事务不实现 liquid 字段级 rollback/process-lock；原版 veto、异常或后置观察不确定时会停止后续事务，并报告可能部分完成。

自动触发只认 AutoAct `r`（自身痊愈）、`r+`（队伍痊愈）、`z`（到早晨）。必须在该休息会话中至少观察到玩家一次 `PassTurn`；之后正常结束或手动取消都算“休息后”。普通 Wait、Wait N、Make Camp 和 zone change 都不触发。

敌对检查、标记为 threat/hostile 的中断，或休息中玩家成功承受正数伤害，会取消本次自动运行；不会在战斗后补跑。普通手动取消不被误判为威胁。休息完成只在下一个空闲 PlayerTurn 尝试一次；开关关闭、非 playable、busy AutoAct、settings/safety gate 拒绝或异常后不会延迟重试。

旧 JSON key `AutoTidyAfterZoneOrRest` 仅为现有 v2/v3 Local 配置兼容而保留，当前运行时含义是 rest-only，完全不观察 zone。更早的 pickup 后 Tidy 同样已退役。

本版本仍为 Beta。首次测试手动或休息后 Tidy 时，请使用可丢弃存档，并确认危险、特殊、mixed、unknown 与 Mod 液体只显示 skip。

### 本地 XML / Wiki

`Local wiki/XML access and item action` 是整个本地信息入口的总开关。开启后，已鉴定物品的 action/context menu 会出现：

`open local wiki/XML panel`

这个面板只读本地 runtime object、blueprint 和 XML 数据，不访问网络 wiki，不修改物品。总开关会在创建 action、处理 command 和最终渲染面板三层重新验证；即使其他 mod 或陈旧 UI 伪造了 command，也不能跳过最后一层。只读 popup 不主动请求退出 inventory，但现代/经典 UI 的实际返回行为仍待游戏内验证。

菜单里的 `Allow full wiki/XML for unidentified items (spoiler)` 默认关闭：

- 关闭时，未鉴定物品不获得 Local Wiki action，直接 handler 和最终 renderer 也会拒绝完整 blueprint/parts/XML。Structured Preview 的列表、搜索、详情和外部报告使用未鉴定名与脱敏文本；已鉴定 root 中引用的未鉴定 ammo、cell 或 reflected object 也独立脱敏。
- 开启时，这些未鉴定 root 和 nested object 可以显示完整本地信息，但 action、面板、Structured Preview 和报告会显式标记 `[SPOILER]`。

现代/经典 inventory UI 与其他 Wiki Mod 的共存仍属于 Beta 测试范围；出现返回界面异常时请附带日志报告。

旧版 Local Wiki inventory action 可能留下原版 bookkeeping 属性。新 handler 在原版处理前消费命令，不再新增这些属性；`Prepare uninstall` 会清理当前 loaded scope 内的旧属性。

### Importance Markers

显示名里会临时加标记，不保存到物品：

- `[unread]`：未读书。
- `[unlearned]`：未学 data disk。
- `[low N%]`：低电量 cell。
- `[important]`：重要目标。
- `[legendary]`：传奇/hero 信号。
- `[ritual]`：水仪式 NPC。
- `[merchant]`：商人。
- `[quest]`：任务对象。
- `[quest-giver]`：当前可可靠识别的任务提供者；不会与 active `[quest]` 重复显示。
- `[trainer]`：稳定训练者信号。
- `[restocks]`：会补货商人。

### Journal Note

以下功能默认关闭，因为会写原版 journal note：

- `Record important target journal notes`
- `Record current location journal note`

Important-target observation 已完全移出 display-name 格式化：显示 marker 不创建 note、不写外部 index，也不分配对象 ID。`Manage important target notes` 保留自动 toggle、一次性可见目标扫描、index 和 cleanup；自动 toggle 默认关闭，开启后在独立 player-turn boundary 扫描可见目标。`Manage current-location note` 同样提供默认关闭的自动 toggle、区域标记 toggle、一次更新和 cleanup；自动更新只在真实换区后运行。

两类 note 都是带固定 Qud Autopilot secret ID/text prefix 的原版 map note。Important-target 外部 index 只是 best-effort 诊断；即使 index 损坏也不覆盖原字节，cleanup 仍以 journal text prefix 兜底。清理前应先关闭对应自动 toggle，否则下一 player turn 或换区可能按启用语义重新创建。真实 journal、切档和换区仍待 disposable-save 验证。

### Psychometry

`Mass psychometry prompt` 开启后，只在玩家从原版 ability list 主动使用 Psychometry ability 的原版 command 时接管。物品 context/action menu 中的 Psychometry 仍是原版单件操作；它不会触发整批确认。Qud Autopilot 不再提供独立的 Preview/Run 菜单命令，因此不存在绕过 ability 入口的批量旁路。

流程固定为：

1. 用玩家当前可见的直接背包做预飞，只计算真正可学的 `N` 个候选。
2. 先询问玩家是否处理这 `N` 件；取消时零激活、零配方修改。
3. 确认后，对首个候选恰调用一次原版 `Psychometry.Activate`，保留 confused、ability 可用性/cooldown 和 Reality Distortion veto；失败时整批停止。
4. Activate 后从当前状态重新规划。只有候选 identity/key 集合发生变化时，才以新的 `N` 再确认一次；未变化时不多弹第二个确认。
5. 每件提交前再做 live revalidation，并在 sample/recipe 成功后只写原版 learned blueprint / known recipe 状态。

候选使用 actor-specific 原版 inventory action、epistemic status 2、复杂度/Sifrah 限制、exact `ActiveBlueprint ?? Blueprint` 以及 exact learned/known recipe 语义。它不添加 Qud Autopilot 自定义 part/effect/system，但会像原版 Psychometry 一样改变角色已学 recipe 状态。

ability UI、Reality Distortion、Sundries 共存、recipe 存档和卸载后读档仍属于 Beta 测试范围。

### Protected Storage

Protected Storage 已退役。运行时 hook、active state path 和新文件创建均已移除；旧文件只保留在迁移备份中，不会重新激活。

### Autoexplore / Auto-dig

已实现：

- 远处非追击的额外感官 hostile 不打断 autoexplore。
- 显示 autoexplore stop reason。
- autoexplore 前可做轻量 reload/pickup/inventory hint。

若 prep 找到附近拾取候选，它会先启动逐回合 pickup 并消费当前这次 `CmdAutoExplore`；拾取结束后需要玩家再次启动 autoexplore。这个自动 prep 路径永远不采用 `PickupPlayerDropped` consent，不会自动捡回玩家故意丢下的物品。

auto-dig 只辅助玩家的手动方向移动，流程是“两次 bump”：

1. 打开 `Explore -> Auto digging (equip tool; bump again)`，并确保原版 `Dig on move` 也开启。
2. 把一件已鉴定、当前可用的原版 digging tool 放在玩家直接背包中。工具必须同时具备原版 `MeleeWeapon`、`DiggingTool` 和 `Drill`；隐藏物品、嵌套容器内物品、未鉴定或当前不 ready 的工具不会使用。
3. 第一次手动 bump 相邻可挖墙时，目标格必须没有 creature 或 door。Qud Autopilot 调用原版 `AutoEquip`，截断本次移动；装备成功会消耗原版 `Equip Item` 动作，并提示 `bump again to dig`。
4. 再 bump 一次。此时 Qud Autopilot 不接管，原版 `GameObject.Move -> Combat/Drill` 链决定确认、伤害、能量、电池、EMP、损坏、命中次数和最终挖掘结果。

第一次 `AutoEquip` 一旦开始，无论原版返回 false、其他 mod 中途 veto、抛异常，或提示/日志本身失败，当前 bump 都不会继续攻击墙；这样不会在同一玩家输入中同时装备和攻击。Qud Autopilot 不会自动换回原武器，玩家需要自行装备。

该功能不会接管 AutoMove、Confused movement、AutoAct、autoexplore 或 `CmdAttackNearest`。Qud Autopilot 自身不 patch `PathAsBurrower`，不添加/移除 `Digging` part、ability、effect 或自定义 Drill，也不让背包工具进行 contextual attack；成功装备后，工具的原版 `EquippedEvent` 仍可像玩家手动装备时一样管理 vanilla `Digging`。装备槽、不可卸/诅咒装备、敌对墙确认、能量/Drill 与其他 Mod 共存仍属于 Beta 测试范围。

## macOS / Harmony

Apple Silicon 原生启动如果出现 `mprotect returned EACCES`，Harmony patch 可能失效。测试本 mod 时优先用 Rosetta/x86_64 启动，并确认 `Player.log` 没有 `MODERROR [Qud Autopilot]`。

2026-07-12 的旧 build 曾在 Rosetta 下因双 by-ref `AutoexploreObjectEvent.CheckForAdjacent` Harmony wrapper 反复抛出 `PlatformNotSupportedException`，调用栈包含 `ParameterInfo.GetTypeInfoCount` 和 `CheckForAdjacent_Patch`，最终卡住游戏。当前 hotfix 已删除该 wrapper 和另外两个重复方法级 patch，改为一个无 by-ref 的 item-event return hook。66-script 真实会话已确认 hook 命中后继续运行、保存且旧指纹为零；普通/adjacent/AutogetOnly 三路径仍需分别记录。若错误指纹再次连续出现，请立即退出、在 Mod Manager 禁用 Qud Autopilot，并保留 `Player.log`。

无图形 batch 启动只能检查 mod 加载，不能替代实际进游戏测试。

## 卸载

卸载前：

1. 关闭可选 journal note。
2. 清理 Qud Autopilot 重要目标/位置 note。
3. 运行 `Prepare uninstall`。
4. 确认 audit 没有 Qud Autopilot 自定义 part/effect/system/object。
5. 保存、退出、禁用或删除 mod。

详细步骤见 `Uninstall.zh-CN.md`。
