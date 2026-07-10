# Qud Autopilot 开发目标

更新日期：2026-07-10

本文档是 `Qud Autopilot` 的开发约束、功能路线图和参考 mod 评估。目标不是照搬现有 Workshop mod，而是把自动化和 quality-of-life 功能统一到一个可配置、可卸载、尽量不污染存档的本地 mod 中。

## 当前实现状态

截至 2026-07-10，本地 `Qud Autopilot` 已经完成这些基础模块：

- 无持久化命令路由：`CommandEvent.Send` Harmony patch 负责拦截主菜单和 Trade UI 命令，不给新存档默认安装玩家 command listener part。
- 统一命令菜单：`QudAutopilot_OpenMenu` 用一个弹窗入口访问状态、安全报告、受保护储物容器、拾取、拆解、装弹、卸载、出售、库存建议、Safe Stack、液体整理、审计和日志命令。
- 日志模块：`Logs/QudAutopilot.log`，支持清空、显示路径、debug/Unity log mirror、命令 trace，并折叠短的重复 Info/Debug 消息为摘要。
- 外部配置：自动创建 `Config/rules/autoget.json`、`disassemble.json`、`sell.json`、`unload.json`、`charge.json`、`liquids.json`、`combat.json`、`Config/state/profile.json` 和 `Config/state/protected_storage.json`。
- 规则引擎：支持 blueprint、显示名、类别、part/tag/property、tinker bits、tier、重量、价值等匹配维度；文本匹配支持 contains 和 `nameFuzzy` / `blueprintFuzzy` / `textFuzzy`，显示名搜索会合并 stripped/no-color、本地化/未识别显示名和 base/display name 变体。
- 安全扫描：默认在自动化前按可配置范围检查可见 hostile，危险时拒绝执行。
- 手动自动拆解：预览/执行命令，走原版 `InventoryActionEvent.Check(..., "DisassembleAll")`；预览显示 item bits、blueprint bit cost、item mod profile 和预计 bits 汇总；执行时 safe mode 下每件物品前重新检查危险状态。
- 可选自动拆解触发：`Auto-disassemble after pickup` 默认关闭；附近/区域拾取实际拿到物品且安全检查通过后，复用现有 `disassemble.json` 规则自动跑一次拆解。
- 手动附近拾取：预览/执行命令，按外部 autoget 规则取当前格和相邻格。
- 区域拾取：预览/执行命令，启动运行时 `OngoingAction`，走到可达匹配物品并拾取，不给地上物品添加 beacon part。
- 区域战利品浏览器：`QudAutopilot_ZoneLootList` 复用区域拾取过滤，按距离、价值、价值/重量、重量、bits 或名称排序，并可用运行时 AutoAct 拾取单个或全部候选。
- 基地/临时箱保护：`QudAutopilot_ProtectedStorage` 把玩家手动登记或 `CmdOpen` / `CmdGetFrom` 近期打开的储物容器记录到外部 JSON；拾取/autoget 会跳过受保护容器格，并在实际 AutoAct 拾取前二次检查。
- 原版 autoget hook：`autoget.json` pickup 规则和铜线选项会影响 `GameObject.ShouldAutoget` / `CanAutoget`，仍不向物品写入自定义 part。
- 游戏内规则编辑器：`QudAutopilot_RuleEditor` 从玩家、背包/装备、当前格和相邻格对象创建 pickup allow/deny、disassemble、sell 规则，写入外部 JSON 并限定当前 profile。
- 手动装弹：预览/执行命令，走原版 `CommandReloadEvent`；预览会报告装备武器 ammo/cell 百分比并标记低弹药/低电量。
- 反应式装弹：可选 patch，空枪射击时改为原版 reload。
- 自动充能/换电池：`QudAutopilot_PreviewCharge` / `RunCharge` 按外部 `charge.json` 的 `charge_target` / `charge_cell` 规则，给玩家直接背包/装备中的低电量或缺电池 socket 设备替换兼容背包电池。
- 弹药回收辅助已撤销：该功能会影响游戏平衡，不再作为开发目标，也不再暴露菜单/选项入口。
- 卸载弹药/电池：预览/执行命令，处理 `MagazineAmmoLoader` ammo 和 `EnergyCellSocket` cell；`unload.json` 可按 ammo/cell 类型过滤，装备物品默认跳过，只有匹配 `unload_equipped_container` 时才处理。
- 自动出售预览/Trade UI 选择：按外部 `sell.json` 规则列出待售候选、跳过原因、总重量和基础价值；交易界面内可用 `QudAutopilot_RunSell` 把候选加入出售清单，但不自动确认交易；执行报告包含 trader、TradeScreen 类型、selected total before/after、选择后端和 refresh attempts。
- 待售标记：规则编辑器可把选中物品 blueprint 写入 `sell.json`，作为外部 JSON 待售标记。
- 库存建议器：列出推荐动作、重复物、bits、sell/disassemble 规则命中、最重候选和最低基础价值/重量候选；当前只读展示，不自动丢弃。
- Safe Stack：手动预览/执行，调用原版 `CheckStack()` 合并保守安全组；排除 data disk、未识别 artifact、液体容器、普通容器、已装 cell 的物品。
- 液体整理：手动预览/执行，按 `liquids.json` 整理纯液体；支持 water/blood/oil/honey/cider/acid/lava/other 分组、reserve、液体电池优先、容器评分和危险/混合/重要容器排除。
- 本地 blueprint/XML 面板：`QudAutopilot_BlueprintPanel` 从玩家、背包/装备和当前格物品中选择对象，显示 runtime parts、blueprint id、继承链、parts、tags/properties、stats、merged XML 摘要、液体、弹匣、电池和增强物品信息；增强段聚合 PV/damage/range、ammo type、弹匣容量、charge/use 等常见字段；item action/context menu 可直接对选中对象打开同一面板。
- 批量 Psychometry：`QudAutopilot_PreviewPsychometry` / `RunPsychometry` 扫描背包可分析 artifact，按 blueprint 去重并批量学习原版 tinker recipe；不写 Qud Autopilot 自定义持久化 part，但会改变原版已学配方状态。
- Debug dump：`QudAutopilot_DebugDump` 只读输出玩家、当前格、背包/装备、交易界面 entries 和 blueprint 摘要到日志，用于进游戏实测和问题定位。
- 运行时显示标记：display-name patch 标记未读书、未学 data disk、低电量 cell、传奇/水仪式 NPC、商人、任务对象、稳定 trainer 信号和会补货商人，不给物品或 NPC 添加自定义 part/effect/property。
- 重要目标 journal note：默认关闭；启用或手动确认后只写原版 `JournalAPI` map note，外部 `important_targets.json` 仅用于去重和清理。
- 自动位置 journal note：默认关闭；启用或手动确认后只维护一条原版 `JournalAPI` map note，并提供 Qud Autopilot note 清理命令。
- Parasang 区域标记：提供 NW/N/NE/W/C/E/SW/S/SE 3x3 方位 helper，用于位置 note 和区域战利品报告；报告显示不写区域对象状态。
- 自动探索中断规则和停止原因：默认开启；patch `ExtraHostilePerceptionEvent.Check`，额外感官发现的远处非追击 hostile 不打断 autoexplore；未忽略的 hostile 感知会显示/记录原因；不给玩家添加 listener part。
- 自动探索前整理：默认开启；按下 `CmdAutoExplore` 前可选执行安全装弹、附近 pickup 白名单和轻量库存提示，不给玩家添加 part。
- 自动挖掘：当前安全暂停；保留已识别 `Drill` part 工具检测，但不再 patch `PathAsBurrower` 或临时加 `Digging` part，后续改成直接撞墙挖掘动作。
- Git 仓库卫生：仓库已连接 `origin`；运行日志、`Config/state`、`.DS_Store` 和本地构建/反编译产物应忽略，不再作为后续提交内容。
- 基础 preview UI：拆解、拾取、区域拾取、区域战利品浏览器、装弹、卸载、出售预览和库存建议器会显示游戏内弹窗列表，同时继续写完整日志。
- 结构化 preview UI：只读浏览背包/装备、拆解候选、待售候选和库存建议列表，支持文本过滤、排序、选中查看详情，并可跳到本地 blueprint/XML 面板。
- Test matrix helper：报告当前地点、库存/区域测试材料、主要开关、安全状态、footprint audit 摘要和下一步手动验证建议；提供 final validation wizard 批量引导剩余非暂缓实测项；可把手动 pass/fail/blocked 结果记录到外部 `test_matrix.json`，汇总剩余 milestone 是否已有最新 pass 证据，导出验证 markdown，并在证据齐全且确认后安全回填三条非暂缓实测 milestone。
- 路径面板：`QudAutopilot_ShowLogPath` 显示 mod/config/rules/state/log 和所有规则 JSON 路径，并尝试复制到剪贴板。
- 规则 profile：`QudAutopilot_SelectProfile` 在 `default`、`minimal-safe`、`tinker`、`rifle-looter`、`merchant-run` 间切换；规则可用 `profiles` 字段限定生效范围，状态保存在外部 `profile.json`。
- 存档痕迹审计：扫描玩家、库存、装备、当前区域对象、game systems 中是否有 `QudAutopilot` 类型/属性残留。
- 卸载准备命令：`QudAutopilot_PrepareUninstall` 运行审计、写日志并给出删除 mod 前的操作提示；当前默认模块没有持久化清理项。
- 用户文档：`UserGuide.zh-CN.md` 和 `Uninstall.zh-CN.md` 覆盖按键绑定、JSON 规则、日志、卸载前审计和配置文件处理。
- Scrap toggle 归一：可选 patch 原版 `Tinkering_Disassemble.ToggleKey`，把 robot limb 归一为同一 scrap key，并对 modded item 去掉 item mod profile 后缀。

还没有完成的核心模块：统一配置 UI。Zone Trade 和结构化 preview 已完成安全浏览版，仍需进游戏验证。自动战斗暂缓，等待现有功能进游戏测试反馈后再推进。

## 核心原则

1. 默认不向存档写入我们的自定义类型。
   - 不给玩家、物品、区域对象添加自定义 `IPart` / `Effect`。
   - 不创建会进入世界、库存或区域的自定义 blueprint 对象。
   - 不默认 `RequireSystem<T>()` 挂载自定义 `IGameSystem` / `IPlayerSystem`，因为系统列表会序列化进存档。
   - 不给物品写自定义 `intproperty` / `property` 当作长期标记，除非该模块明确标记为“会留下痕迹”。

2. 默认状态放在存档外。
   - 规则、黑名单、白名单、按键行为、自动出售配置使用外部 JSON。
   - 可以使用 `Options.xml` 做简单开关；复杂规则不要塞进游戏存档的 `GameState`。
   - 外部配置丢失时，mod 应该退回到保守默认值，而不是破坏存档。

3. 自动化必须可解释、可中断。
   - 默认只在玩家显式按键时执行批处理。
   - 后续可增加“安全空闲自动触发”，但必须检查敌意生物、危险地形、饥饿/负重/燃烧/流血等状态。
   - 自动战斗默认“一次按键一步动作”，不要默认连续托管角色。

4. 可以卸载优先于功能炫技。
   - 如果某功能必须写 journal note、activated ability 或 custom part，默认关闭，并在 UI 和文档中标明。
   - 为所有可能留下痕迹的模块提供 `Prepare Uninstall` 命令。
   - 维护一个“存档痕迹审计”工具，列出当前存档中是否存在我们的类型名、属性或 journal 标记。

## Qud 能否实现“卸载后不崩溃”

大体可以实现，但不能靠侥幸。

本体序列化逻辑显示：`GameObject` 保存时会保存 `Effect`、`PartsList`、注册事件、属性和系统列表；`IPart.Load` 读不到类型或读失败时会跳过该 part 的 block，`SerializationReader.ReadGameObjects` 也有恢复逻辑。这解释了为什么一些 mod 卸载后会报错但还能继续。但是这不是零风险设计：自定义 blueprint、复杂 event bind、custom system、或者写入对象引用的字段，都可能造成更难恢复的问题。

我们的结论：

| 类别 | 默认策略 | 原因 |
| --- | --- | --- |
| Harmony patch | 允许 | 不直接写入存档；删 mod 后 patch 消失。 |
| Runtime static cache | 允许 | 进程内状态，不保存。 |
| 外部 JSON 配置 | 允许 | 和存档分离。 |
| `Options.xml` | 允许 | 游戏配置层，不是角色对象。 |
| 玩家 `IPart` / 物品 `IPart` | 默认禁止 | 类型名和字段会进存档。 |
| `IPlayerSystem` / `IGameSystem` | 默认禁止 | `XRLGame.Systems` 会保存。 |
| 自定义 activated ability | 默认禁止 | ability id 会存在玩家能力列表中，需要清理。 |
| Journal note | 可选 | 使用原版系统，但会改变存档内容。 |
| 自定义 object blueprint | 禁止 | 卸载后 blueprint 缺失风险高。 |

当前骨架已按这个原则调整：`QudAutopilot_ShowStatus` 通过 Harmony 拦截 `CommandEvent.Send`，不再给玩家挂载命令监听 part。保留的 `QudAutopilot_CommandListener` 只是旧开发存档的清理壳，读档后会自删。

## 架构目标

### QudUX 代码结论

QudUX 是最值得参考的 UX mod，但它的默认架构不适合我们的“卸载后尽量无痕”目标。

可吸收的部分：

- `QudUX_AutogetHelper` 的 per-blueprint 自动拾取禁用思路。它用外部 `QudUX_AutogetSettings.json` 保存 `ShouldAutoget:<Blueprint>`，这和我们的外部 JSON 方向一致。
- `QudUX_AutogetManagementScreen` 的管理界面思路。我们可以做成统一规则管理，而不是只处理“禁用 autoget”。
- `QudUX_QuickPickupPart` / `PickupSelection` 的按类别选择、区域扫描、AutoAct 走向目标拾取思路。我们应把状态放在运行时队列，不把 quick-pickup 设置写入玩家 part。
- `LookExtender` 和 legendary journal 标记的交互方式。可以参考按钮注入和批量标记，但 journal note 模块必须默认关闭。
- Inventory/Trade/Look/Conversation 的 screen extender 模式。适合作为 UI 注入参考，但实现时要避免给 holder/player `RequirePart` 保存 screen state。

不能照搬的部分：

- `QudUX_PartAdder_Mutator` 在新角色创建时给玩家 `AddPart<QudUX_AutogetHelper>()`、`QudUX_CommandListener`、`QudUX_ConversationHelper`、`QudUX_LegendaryInteractionListener`、`QudUX_QuickPickupPart`。
- `QudUX_PartAdder_OnLoad` 在读档后继续 `RequirePart` 这些玩家 part。
- `QudUX_QuickPickupPart.SaveData/LoadData` 会把 quick-pickup 设置写入玩家 part。
- QudUX 自带 `UninstallQudUX` wish，说明作者也需要专门清理存档痕迹。我们的默认模块要避免走到这一步。

我们的替代策略：

- 命令监听用 Harmony patch `CommandEvent.Send`，不挂玩家 part。
- 菜单/物品动作通过 `OwnerGetInventoryActionsEvent` 等原版事件的 targeted patch 注入。
- 所有规则和 profile 写外部 JSON。
- 只有明确标记为“会留下痕迹”的可选模块，才允许写 journal note 或原版状态，并且必须提供清理命令。

### 1. 命令和设置

- 所有手动操作先挂在 `Mod: Qud Autopilot` 分类下。
- 自定义命令通过 Harmony prefix 截获，不使用玩家监听 part。
- 复杂配置统一为外部 JSON：
  - `rules/autoget.json`
  - `rules/disassemble.json`
  - `rules/sell.json`
  - `rules/unload.json`
  - `rules/liquids.json`
  - `rules/combat.json`
  - `state/profile.json`
- JSON 规则支持导入/导出，方便跨角色复用。

### 2. 规则引擎

规则匹配维度：

- blueprint id：例如 `Desert Rifle`、`Steel Helmet`。
- tinkering blueprint：使用 `GetTinkeringBlueprint()` 归一化 modded item。
- 显示名：使用去颜色、去冠词、去数量后的本地化显示名。
- 模糊匹配：包含、前缀、正则、简单 fuzzy score。
- inventory category：武器、弹药、食物、书、工具、液体容器等。
- part/tag/property：例如 `TinkerItem`、`Wire`、`LiquidVolume`、`MissileWeapon`。
- tinkering bits：读取 `TinkerItem.Bits`，用 `BitType` 解析 tier 和材料类型。
- tier、重量、价值、价值/重量、是否已识别、是否重要物品、是否任务物品。

默认规则永远保守：不处理特殊物品、任务物品、未识别高复杂度 artifact、装有液体的容器、玩家刚丢下的物品。

## 功能路线图

### Phase 0：安全底座

目标：

- 完成无持久化命令路由。
- 完成外部 JSON 设置读写。
- 完成规则引擎最小版。
- 完成危险检查：附近敌意生物、可见敌人、自动探索中断条件、玩家状态。
- 完成 `Prepare Uninstall` 和 `Audit Save Footprint`。

验收：

- 新建角色、保存、退出、删除 mod 后不出现我们的 part/system/object 类型残留。
- 启用/禁用 mod 只影响运行时行为和外部配置。

### Phase 1：自动拾取与自动拆解

#### 自动拾取

功能：

- 按 bit、名称、id、本地化显示名、类别、tag/part 规则自动拾取。
- 支持 allowlist、denylist、优先级和临时规则。
- 支持 QudUX 式“对这个 blueprint 禁用/启用 autoget”的菜单，但状态存在外部 JSON，不写 `GameState`。
- 支持铜线自动拾取：默认只在 Argyve 相关任务阶段拾取，支持最短长度阈值。

实现方向：

- Harmony patch `GameObject.ShouldAutoget` / `CanAutoget`。
- 对 ammo、harvestable、examiner 等会通过 `AutoexploreObjectEvent` 单独处理的对象补 patch。
- 不给地上物品加 beacon part；需要“选择区域物品后自动拾取”时，使用运行时内存队列和 `AutoAct.Action`。

参考：

- QudUX 的 per-blueprint autoget 设置。
- Copper Wire Auto-Pickup 的 wire 条件。
- Autoget Blacklist 的负向规则和 harvest/ammo patch。
- Zone Loot List 的区域物品扫描，但不采用它的持久化 beacon 方案。

#### 自动拆解

功能：

- 按 bit 筛选：例如自动拆解含 `B/C` 低级材料的物品，或只拆解会产出指定 tier 以下 bit 的物品。
- 按 id/显示名模糊筛选：例如 `rifles`、`desert rifle`、`low tier rifle`。
- 按类别筛选：低阶枪、低阶近战武器、金属椅、无价值 artifact 等。
- 支持“拾取后立即拆解”和“手动扫描背包并拆解”两种模式。

触发策略：

- MVP：只提供手动命令 `Autopilot: Disassemble Matching Items`。
- Phase 1.5：可选“无敌人、非战斗、非燃烧、非流血、非超重临界”时自动执行。
- 不默认 patch 原版 scrap toggle 到 `GameState`；我们的规则不写入原版 `ScrapToggle_*`。

实现方向：

- 用 `Tinkering_Disassemble.WantToDisassemble` 的安全条件作参考。
- 用 `TinkerItem.CanBeDisassembled(actor)` 和 `InventoryActionEvent.Check(item, player, item, "DisassembleAll", Auto: true)` 走原版拆解流程。
- bit 信息从 `TinkerItem.Bits` / `TinkerItem.GetBitCostFor()` 获取。

### Phase 2：液体整理

功能：

- 一键整理所有库存/装备中的纯液体。
- 按液体类型启用：water、honey、cider、oil、acid、blood、lava、other。
- 支持保留指定 drams，方便出售、丢弃或日常携带。
- 支持液体电池补充，尤其是 biodynamic cell / liquid-fueled cell。
- 支持酸、岩浆等危险液体的容器约束。

算法：

1. 扫描玩家库存和装备，收集 `LiquidVolume`。
2. 排除 sealed、未知、混合液体、任务/重要容器。
3. 按液体 id 分组；液体电池按燃料类型分组。
4. 给容器打分：
   - 液体电池优先填充。
   - 自动收集容器降低优先级，避免破坏玩家收集策略。
   - 穿戴 camel bladder / suspensor 优先。
   - 容器自重低者优先。
   - 容量大者优先。
   - 酸需要无机容器，岩浆需要耐火容器。
5. 将同组液体向高分容器集中。
6. 如果设置 reserve，从集中容器转出指定保留量到轻容器。
7. 输出一条摘要，不刷屏。

当前 MVP 已实现为显式预览/执行命令，不挂玩家 part，不自动触发；仍需要进游戏实测酸/岩浆容器兼容性和液体电池行为。

参考：

- Manage Liquids 的容器排序和 reserve 设计。
- Consolidate Liquids 的简单“选中液体集中”交互。

### Phase 3：自动战斗与自动装弹

本阶段当前暂缓，等现有非战斗自动化和信息增强功能进游戏测试后再推进。

#### 自动战斗

默认原则：

- 只做一步，不做连续托管。
- 低血量、敌人数量过多、不明敌人、危险地形、被点燃/流血/中毒/相位异常时拒绝执行。
- 不自动使用会永久消耗、可能误伤友军、可能破坏中立关系的能力，除非规则明确允许。

动作选择：

- 如果相邻敌人安全可攻击：近战攻击。
- 如果有可射击敌人、弹药充足、命中线安全：远程攻击。
- 如果武器空弹且规则允许：装弹。
- 如果敌人不相邻但路径安全：移动一步接近。
- 如果无安全动作：提示原因。

技能规则：

外部 JSON 配置技能优先级和条件：

- 触发条件：玩家 HP%、敌人 HP%、敌人数、距离、目标类别、cooldown、charge、弹药、是否 boss/legendary。
- 目标选择：最近、最弱、最高威胁、正在攻击玩家、可被技能命中且不会误伤。
- 风险门槛：是否允许 friendly fire、是否允许破墙、是否允许消耗 rare item。

参考：

- Automated fight and movement 的最近敌人、一步移动、空枪装弹模式。
- More Modding Goodies 的 ranged combat event 可以后续参考，但不作为硬依赖。

#### 自动装弹

功能：

- 射击空枪时自动装弹，替代弹窗。
- 可选“战斗外主动补满弹匣”。
- 可选检查周围敌人。

策略：

- 反应式装弹：当玩家主动开火且空弹，直接触发原版 reload。这和 Automatically Reload 一致，风险较低。
- 主动装弹：只在无可见敌意生物、没有危险状态、玩家没有正在执行自动行动时执行。

### Phase 4：信息增强、标记、本地 Wiki

#### 标记书籍和数据盘

目标：

- 显示 unread book、unlearned data disk、已学 data disk。
- 不像 Highlight unread 那样给每本书/盘添加自定义 part。

实现方向：

- patch 显示名或 tooltip 的生成过程，运行时判断是否已读/已学。
- 状态尽量查询原版 journal/recipe/读过标记。
- 如果原版没有可靠状态，做外部 profile 记录，并提供“根据当前库存/区域重扫”。

#### 本地 Wiki / 本地 XML 按钮

目标：

- 已实现：在 item action / context menu 中增加 `open local wiki/XML panel` 入口；命令版 `QudAutopilot_BlueprintPanel` 已完成。
- 已实现：优先打开本地信息面板，而不是网络 wiki。

数据来源：

- 游戏本体 XML：`CoQ.app/Contents/Resources/Data/StreamingAssets/Base/ObjectBlueprints.xml`。
- 合并后的 blueprint 数据优先用 `GameObjectFactory.Factory.GetBlueprint()`，避免只读 base XML 而漏掉 mod merge。

展示内容：

- blueprint id、继承链、parts、tags/properties、inventory category、tier、bits、value/weight、液体容量、ammo/cell 信息。
- 对本地 XML 中可定位的 blueprint 显示来源片段和搜索入口。

参考：

- Let Me Wiki That For You 的 description button 注入方式。
- Show Weapon, Item Stats 的信息展示范围。

#### 增强物品信息

优先做：

- tinker bits 和拆解预期。
- 价值/重量、水滴等价价值。
- 容器容量和液体用途。
- 弹匣容量、ammo type、已知 charge/use 次数。
- 武器 PV/damage/range 的轻量摘要。

暂缓：

- 复杂平均伤害模拟。
- 会改变 data disk 生成名的显示名 patch。

### Phase 5：自动探索、自动挖掘、位置记录

#### 自动探索增强

功能：

- 已实现：参考 Autoexplore+，额外感官发现但未锁定玩家、距离足够远的敌人不打断探索。
- 后续增强安全策略：敌人类型、是否可飞/远程、是否在路径上、是否可见、是否正在追击。
- 已实现：支持自动探索前的自动整理：安全装弹、拾取白名单物品、轻量库存提示。

#### 自动挖掘

目标：

- 已实现：背包中有已识别 pickaxe / jackhammer 等 `Drill` 工具时，autoexplore pathing 可以通过可挖墙体。
- 已实现：不给当前武器添加 custom drill part。
- 已实现：不给玩家添加 custom digging part。

实现方向：

- 已实现：识别玩家背包/装备中的已识别 drill 工具。
- 已撤下：`PathAsBurrower` / `AllowDigging` / 临时 `Digging` part 路径。测试显示临时添加原版 `Digging` 会反复授予玩家 `Dig` activated ability。
- 待实现：撞墙时读取 carried drill 工具，对目标墙执行一次等价挖掘动作并耗费一回合；不能给玩家、武器或工具写入临时 part。

参考：

- Auto Digging Tool 的工具检测和路径思路。
- 但避免它给玩家/武器写 part 的默认路径。

#### 自动位置记录

功能：

- 已实现：进入新区时可选更新 `Qud Autopilot: Your current location`。
- 已实现：可选在 note 上追加 NW/N/NE/W/C/E/SW/S/SE 区域标记。
- 已实现：区域战利品报告显示当前 parasang 区域标记。

存档策略：

- 这是原版 JournalAPI 内容，仍会改变存档。
- 已实现：默认关闭，标记为“会留下 vanilla journal note”。
- 已实现：提供删除/清理我们生成 note 的命令。

### Phase 6：自动出售和交易辅助

目标：

- 一键选择可出售物品，而不是默认直接确认交易。
- 规则可复用自动拾取/拆解规则：按名称、id、类别、bit、价值/重量、重量、是否重复、是否已读/已学、是否任务/重要。

模式：

1. Trade UI 内“一键加入出售清单”。
   - 玩家和商人对话进入交易界面后，命令自动选择匹配物品。
   - 玩家确认后才执行 `Offer`。
   - 当前 MVP 通过 `TradeUI.SetNumberSelected` 选择候选物品，不调用 `PerformOffer`。

2. 背包内“标记为待售”。
   - 状态在外部 JSON 或运行时内存中。
   - 遇到商人时提示一键加入清单。

3. 自动拾取待售物。
   - 可选功能：拾取高价值/重量比物品，低于阈值不拾取。
   - 不直接把物品变成水滴；没有商人时直接换水属于作弊模式，默认不做。

安全规则：

- 不卖已装备物、任务物、特殊物、未读书、未学 data disk、装有非水液体的容器、玩家收藏标记物。
- 低价值沉重物默认建议丢弃/拆解，不自动出售。

## 参考 mod 维护状态

| Mod | 状态判断 | 对我们的意义 |
| --- | --- | --- |
| QudUX | 页面显示“当前不适配”；作者 2025-05-15 评论建议暂时不要使用并欢迎 PR；最后更新 2024-01-19。 | 功能设计和 UI 参考价值高，但代码需要谨慎移植，不能照搬持久化 player parts。 |
| Zone Loot List | Workshop 显示 2025-02-09 更新；评论区仍有作者回复；文档说明可卸载但会先报一次错。 | 区域拾荒和价值排序是强参考；beacon part 方案不适合我们的默认架构。 |
| Manage Liquids | Workshop 显示 2024-08-25 更新；本地 git 最后提交同日；评论区有人询问自动补 biodynamic cell。 | 液体算法强参考，但当前实现是玩家 `IScribedPart`，我们要改为命令 patch/运行时服务。 |
| Autoexplore+ | Workshop 显示 2026-05-01 更新；作者同日回复已支持 Electromagnetic Sensor，但评论仍有人反馈无效。 | 适合参考感官敌人中断规则；需要做更多测试和可视化诊断。 |
| Autoget Blacklist | Workshop 显示 2025-11-22 更新；作者在线；评论区希望变成所有物品通用黑名单。 | 直接对应我们的规则引擎需求；但它用 `IPlayerSystem` 和 `GameState`，默认不照搬。 |
| Automatically Reload | Workshop/评论显示 2025-08-09 修复；作者回复“I fixed it”。 | 功能边界清晰，适合做成我们的反应式装弹模块。 |
| Auto Digging Tool | 本地 Workshop 描述写明卸载会有一次缺失 mod 报错；代码给玩家/武器临时添加 part。 | 思路可用，但默认实现要改为无 part patch。 |
| Automatic Player Location Note | Workshop 显示 2025-11-10 更新，无评论；说明可卸载，但区域标记会留在 journal note 中。 | 可作为可选模块，不作为默认无痕模块。 |
| Show Weapon, Item Stats | Workshop 显示 2025-01-20 更新；说明以 Harmony 增加文本，不写数据，但也提到“加入既有存档有 bug”。 | 信息增强范围很有价值，但我们先做轻量且不改 data disk 名称的版本。 |
| Shopping List | Workshop 显示 2025-03-27 更新，作者 2026 评论 Steam 可能下发旧版本，建议从 GitHub latest 获取。 | 商人扫描和规则匹配强参考；持久化购物清单不适合直接并入默认模块。 |
| Caves of Qud Expanded | Workshop 显示 2025-07-26 更新，但作者说明已 step away，不期待新增内容；评论仍有“是否还能用”的问题。 | 大型内容 mod 仅作兼容测试对象，不作为自动化代码参考。 |
| More Modding Goodies! | Workshop 显示 2025-05-05 更新，是 modder library。 | 可参考事件封装和调试 wish；我们不应强依赖它，以免增加用户依赖链。 |
| M32's QoL | Workshop 显示 2026-04-05 发布、2026-04-13 更新；描述写明轻量测试，2026-07 评论报告 zone trade 会误含同伴库存，autoloot 会从玩家箱子取物。 | 功能组合非常贴近我们的目标；必须重写安全过滤和无痕实现，不能照搬玩家 `IScribedPart`。 |
| Sundries | Workshop 显示 2024-09-27 发布、2025-05-22 更新；作者 2025-07 回复说 submodule-management 已 deprecated 但遇到 bug 会修；评论中 1.0.4 freeze 已修。 | 模块化、默认关闭、scrap 归一、批量 Psychometry、Take All 过滤值得学习；item hauling 的玩家 part 不适合默认启用。 |
| Caves of Quick Menu | Workshop 显示 2021-09-10 发布、2025-07-23 更新；说明支持统一 input manager。 | 强参考少按键命令面板；但它用 `PlayerMutator` 加 listener，我们应继续用 Harmony 命令路由。 |
| Recoverable Arrows | Workshop 显示 2024-08-19 发布、2024-08-23 更新；页面说明有 uninstall keybind，未清理也只会读档时报一次错。 | 因平衡影响，不再做弹药回收；仅保留“不要给投射物/目标写自定义 part”的卸载风险经验。 |
| You Spot a Legendary! | 本地 manifest 版本 1.4.1；Workshop 描述说明 1.3 起默认自动加 journal note；代码通过 `GivesRep.Register` 给 NPC `RequirePart`。 | 重要目标提醒有价值；我们的默认实现要避免给 NPC 加 part，journal note 必须 opt-in。 |
| You Pass by.. Nothing! | 本地 manifest 版本 1.3.9；代码只临时切换 terse 和 patch 液体接触文本。 | 日志降噪很适合加入，但应统一为“自动化摘要 + 噪声过滤”模块。 |
| BetterTime | 本地 manifest 版本 1.0；小型显示 patch，提供昼夜条和 24 小时时钟。 | 可并入信息增强，不影响存档。 |
| Parasang Region | 本地 manifest 版本 1.1.0；小型 `Zone.DisplayName` patch，可在 lost 时隐藏，可要求 Mind's Compass。 | 自动位置 note 和区域拾取 UI 可复用 9 宫格区域标记。 |
| submodule-management | Workshop 描述明确已 deprecated，因为本体已有等价功能，不再更新。 | 不作为依赖；如果要条件加载 XML，使用本体 mod manifest 能力。 |

## 2026-07-10 Workshop 对照后的路线修订

当前对照结论：`Qud Autopilot` 不需要继续追求“把每个单独 Workshop mod 都照搬一遍”，而是应该保持统一菜单、外部规则和卸载安全，把重叠功能收敛成少数稳定模块。

近期优先级：

1. 仓库卫生和分发：日志、`Config/state`、`.DS_Store`、本地构建/反编译产物不能继续跟踪；这些只属于本机测试环境。
2. 规则菜单降复杂度：自动拾取、自动拆解、自动交易仍然是唯一需要玩家规则系统的三类模块；pickup/disassemble/buy/sell 的 preview 来源和实际执行要保持一致。
3. Auto-dig 改为无 part 方案：不再使用 `PathAsBurrower`、`AllowDigging` 或临时 `Digging` part；下一步只做“撞墙时读取 carried Drill 工具并对目标墙执行一次等价挖掘动作”。
4. Tidy Pack 自动触发降频：不再每次拾取后自动运行。候选触发点是每日一次、睡眠/长休后、切区后、或玩家主动菜单执行；具体间隔需要再测试后决定。
5. Trade 模块实测：保留“不自动成交”的边界，下一步验证 sell/buy 选择数量、totals 刷新、保留水提示和 Zone Trade 安全过滤。
6. 原版 message log 降噪：参考 `You Pass by.. Nothing!` 过滤 watervine/blocked path 等重复消息，但必须做成独立开关，避免吞掉危险提示。
7. 本地 XML/Wiki 和 importance markers polish：继续完善 item action / Look 入口，增强 `[quest]`、`[trainer]`、`[restocks]` 信号可靠性。

明确暂不做：

- ammo recovery：用户已确认影响平衡，删除目标。
- 混合液体合并：收益低，风险高。
- Steam Deck 特化：用户当前无法测试。
- Milestone 9 自动战斗：暂缓，等非战斗 QoL 稳定后再讨论。

## 社区需求和新增建议

这些来自 Workshop 描述/评论、本地源码阅读、Steam Community 和 Reddit，适合纳入 backlog：

### 本轮外部社区输入

- Steam `Quality of Life Feature Request`（2026-04-21）：玩家希望 auto-explore 被按住移动键打断后能无缝转入持续移动，也提到远处敌人反复打断会破坏流程。对应目标：自动探索中断原因诊断、远处低威胁敌人策略、键盘连续移动兼容。
- Steam `Disassemble all scrap shortcut`（2023-09）：玩家讨论自动拆解/拆解全部会把玩家踢出库存、拆解耗时可能导致敌人接近；有人建议按 autoexplore/wait 规则逐步拆解并在看到敌人时停下。对应目标：我们的拆解必须一件一件走安全检查，而不是一次模拟大量时间。
- Steam `[feature] Tag items as "to sell"`（2024-11-20）：玩家希望有“vendor junk / sell all junk”并在交易时一键卖出。对应目标：待售标记、交易界面一键加入出售清单、库存去噪。
- Steam `Psychometry Activated Ability Identifies/Learns all Eligible Items in Inventory`（2025-09-09）：玩家希望 Psychometry 批量处理库存内所有符合条件 artifact。对应目标已完成 MVP：批量 Psychometry / 批量学习蓝图模块。
- Reddit `Good QoL workshop mods?`（抓取日期 2026-07-09）：玩家推荐 Shopping List、Auto journal、Auto loot、Tidy Ability bar、You Pass by Nothing。对应目标：商人扫描、位置记录、自动拾取、能力栏/命令面板、日志降噪。
- Reddit `Must-have mods?`（抓取日期 2026-07-09）：玩家特别提到“背包里有 pickaxe/jackhammer 就能挖，不用装备”的自动挖掘减少微操。对应目标：无持久化 auto digging。
- Reddit `Let's play: There's a mod for that!`（抓取日期 2026-07-09）：玩家希望 cooking screen 高亮食材时显示效果，也希望库存按重量排序以便超重时快速丢重物。对应目标：烹饪/物品信息增强、重量/价值排序、丢弃建议。
- Reddit `UI...so bad, please help`（抓取日期 2026-07-09）：玩家抱怨库存和商人/箱子管理需要大量滚动。对应目标：堆叠、过滤、区域交易、快速滚动和待售清单。
- Reddit `Recommended Mods`（抓取日期 2026-07-09）：玩家近期仍推荐 Sort By Weight Efficiency、Rabbit Baskets、Auto Reload。对应目标：价值/重量排序、容器空/满可视化、自动装弹。

### Backlog 候选

- 通用 autoget 黑名单/白名单：Autoget Blacklist 评论区明确有人希望所有物品都能禁用自动拾取。
- 液体电池自动补充：Manage Liquids 评论区有人询问 biodynamic cell 自动补血液。
- 未读/未学标记：Show Weapon, Item Stats 评论里有人希望有 readable/data disk 指示，Highlight unread 也证明需求存在。
- 自动探索对感官敌人的误中断诊断：Autoexplore+ 评论里多次出现“不生效”反馈，我们应提供调试提示说明为什么停止。
- 交易批处理：Tyrir 的 Bulk Trader Services、Shopping List、Zone Loot List 都说明社区在商人、价值/重量、修理/充能批处理上有需求。
- 能量/弹药提醒：可以参考 Battery Buddy 类思路，加入“电池耗尽/弹药不足/备用弹药不足”提示。
- 快捷命令：可参考 Easy Commands，把清洁、换手雷、使用 tonics、灭火/倒水等高频动作放进命令菜单。
- 日志降噪：可选隐藏重复无价值消息，例如路过植物、拾取琐碎物、自动整理摘要。
- 配置 profile：按角色类型切换规则，如枪械流、真菌/收集流、纯近战、商人搬运流。
- 区域商人交易：已完成安全浏览版；当前只汇总当前 zone 的有效商人直接库存，并打开对应原版 Trade UI，不做虚拟物品合并。后续重点是进游戏验证和 UI polish。
- 库存堆叠：打开库存或交易时尝试安全堆叠相同物品；必须排除 data disk、未识别 artifact、液体容器、普通容器、有 cell 的物品、带独特属性的物品。
- 卸载全部弹药/电池：参考 M32's QoL；默认只处理未装备物品，并提供预览。
- 容器空/满显示：Rabbit Baskets 类需求可并入信息增强，显示箱子/包裹是否为空、液体容器容量是否满。
- 批量 Psychometry：已完成 MVP；后续 polish 可继续参考 Sundries 和 Steam 请求，强化分组 UI 和过复杂物品解释。
- 烹饪食材效果提示：在 cooking screen 高亮食材时显示效果，减少来回切界面。
- 继续扩展拾取/交易保护：已实现近期使用储物容器、玩家刚丢弃物过滤，以及 Zone Trade 对同伴/奴隶/玩家拥有生物/玩家容器/非商人库存的排除；后续靠进游戏测试补边界 case。

## 后续功能建议

### 第一优先级：完善当前已做模块

1. 简化自动拾取/拆解/交易的规则菜单和 preview 来源，让玩家能清楚看到“哪些真实物品会被处理、为什么”。
2. 继续强化区域拾取的 M32 风险保护：不拿容器内物品、不拿 owned 物、不拿同伴库存；玩家掉落物是否拾取保持显式开关。
3. Trade UI 买入/卖出和 Zone Trade 进游戏实测：确认选择数量、totals 刷新、退出交易后状态正常。
4. 原版 message log 降噪：先只做可选低风险过滤，不影响警告、战斗、敌人和危险提示。

### 第二优先级：库存/交易批处理

1. `Vendor Junk` / `Buy` 增强：更像 Shopping List 的目标匹配、保留水执行、候选列表解释。
2. `Tidy Pack` 自动触发重做：改成长间隔/低频触发；不再在每次拾取后运行。
3. `Safe Stack` polish：继续排除液体容器、普通容器、有 cell 物品和 artifact，避免 M32 那类堆叠副作用。
4. `Unload All` polish：补更多 ammo/cell 示例规则和实际游戏验证。

### 第三优先级：信息增强和液体 polish

1. Look / item description 本地 XML/Wiki 按钮：已完成 item action 入口；后续 polish 是现代 Look UI 深度接入。
2. 重要物品/NPC 标记：未读书、未学 data disk、低电量 cell、传奇/水仪式 NPC、商人、任务对象、稳定 trainer 信号、会补货商人。
3. 液体整理 polish：实测酸/岩浆/液体电池，补结构化预览 UI 和更多 reserve 模板。

### 第四优先级：更高风险自动化

1. 自动探索增强：远处低威胁敌人不打断、显示停止原因、支持安全继续。
2. 自动挖掘：改成撞墙时用背包挖掘工具直接处理目标墙，不给玩家/武器加 part，不授予 `Dig` ability。
3. 一步自动战斗：当前暂缓；恢复后只执行单步安全动作，先做近战/装弹/射击，再加入技能规则。
4. 位置 note、批量 Psychometry 和重要目标 note 的进游戏实测与 UI polish。

## 后续开发顺序

从当前代码状态开始，建议按这个顺序继续：

1. `Repository hygiene`：忽略并停止跟踪本地日志/状态；后续提交只包含源码、默认规则和文档。
2. `Phase 1 polish`：简化自动拾取/拆解/交易规则 UI，确保 preview 与执行同源。
3. `Phase 2A`：Trade UI 买卖、Zone Trade、本地 XML/Wiki、importance markers 进游戏实测和 polish。
4. `Phase 2B`：Tidy Pack 自动触发改成长间隔；Safe Stack、液体整理、Unload All 继续补边界。
5. `Phase 3`：auto-dig 无 part 直接挖墙实现，之后再做自动探索继续策略。
6. `Phase 4`：一步自动战斗和技能规则。该阶段当前暂缓，等进游戏测试反馈后再推进。

## 暂不做或默认关闭

- 默认连续自动战斗。
- 默认自动卖出并自动确认交易。
- 默认把拾取物直接转换成水滴。
- 默认写 journal note。
- 默认给物品添加持久化 beacon/custom part。
- 默认修改角色 body、技能树、派系、世界对象。
- 默认读取网络 wiki。

## 需要进一步验证

- `CommandEvent.Send` patch 在所有输入层（键盘、鼠标、现代 UI）下是否都能拦截我们的命令。
- 自动拆解是否在所有容器、堆叠、modded item 上都能安全走 `InventoryActionEvent.Check(..., "DisassembleAll")`。
- 现代 Look UI 是否还需要除 item action 外的显式按钮，并是否额外展示 base XML 来源片段。
- 自动出售在 trade screen 里设置 `NumberSelected` 后，UI 是否立即刷新 totals。
- 自动挖掘的直接撞墙挖掘动作应调用哪个原版 `Drill`/`Diggable` 方法，才能既造成正确伤害又不临时修改玩家或武器。
- 外部 JSON 配置路径在 macOS/Steam Workshop/local mod 两种安装形态下是否稳定可写。

## 参考来源

- Steam Workshop: QudUX, https://steamcommunity.com/sharedfiles/filedetails/?id=1804499742
- Steam Workshop: Zone Loot List, https://steamcommunity.com/sharedfiles/filedetails/?id=3302350080
- Steam Workshop: Manage Liquids, https://steamcommunity.com/sharedfiles/filedetails/?id=3316416182
- Steam Workshop: Autoexplore+, https://steamcommunity.com/sharedfiles/filedetails/?id=3381719962
- Steam Workshop: Autoget Blacklist, https://steamcommunity.com/sharedfiles/filedetails/?id=3609451514
- Steam Workshop: Automatically Reload, https://steamcommunity.com/sharedfiles/filedetails/?id=3106631574
- Steam Workshop: Automatic Player Location Note, https://steamcommunity.com/sharedfiles/filedetails/?id=3600093370
- Steam Workshop: Show Weapon, Item Stats, https://steamcommunity.com/sharedfiles/filedetails/?id=3371639487
- Steam Workshop: Shopping List, https://steamcommunity.com/sharedfiles/filedetails/?id=3092205971
- Steam Workshop: Caves of Qud Expanded, https://steamcommunity.com/sharedfiles/filedetails/?id=1134036260
- Steam Workshop: M32's QoL, https://steamcommunity.com/sharedfiles/filedetails/?id=3700210376
- Steam Workshop: Sundries, https://steamcommunity.com/sharedfiles/filedetails/?id=3339009682
- Steam Workshop: Caves of Quick Menu, https://steamcommunity.com/sharedfiles/filedetails/?id=2598364703
- Steam Workshop: Recoverable Arrows, https://steamcommunity.com/sharedfiles/filedetails/?id=3312620817
- Steam Workshop: You Spot a Legendary!, https://steamcommunity.com/sharedfiles/filedetails/?id=3507307896
- Steam Workshop: You Pass by.. Nothing!, https://steamcommunity.com/sharedfiles/filedetails/?id=3395456880
- Steam Workshop: BetterTime, https://steamcommunity.com/sharedfiles/filedetails/?id=2193656599
- Steam Workshop: Parasang Region, https://steamcommunity.com/sharedfiles/filedetails/?id=3378838111
- Steam Community: Quality of Life Feature Request, https://steamcommunity.com/app/333640/discussions/2/802345591601375666/
- Steam Community: Disassemble all scrap shortcut, https://steamcommunity.com/app/333640/discussions/2/3825300093325162019/
- Steam Community: Tag items as to sell, https://steamcommunity.com/app/333640/discussions/2/4628106589631478630/
- Steam Community: Psychometry batch request, https://steamcommunity.com/app/333640/discussions/2/598537219702226378/
- Reddit: Good QoL workshop mods?, https://www.reddit.com/r/cavesofqud/comments/1k7qac5/good_qol_workshop_mods/
- Reddit: Must-have mods?, https://www.reddit.com/r/cavesofqud/comments/1umozfp/musthave_mods/
- Reddit: Let's play: There's a mod for that!, https://www.reddit.com/r/cavesofqud/comments/1hnjkx0/lets_play_theres_a_mod_for_that/
- Reddit: UI...so bad, please help, https://www.reddit.com/r/cavesofqud/comments/18a0hw2/uiso_bad_please_help/
- Reddit: Recommended Mods, https://www.reddit.com/r/cavesofqud/comments/1u402vk/recommended_mods/
- 本地本体反编译观察：`SerializationReader`、`GameObject`、`IPart`、`XRLGame`、`Tinkering_Disassemble`、`TinkerItem`、`TradeUI`
- 本地 Workshop 源码：`~/Library/Application Support/Steam/steamapps/workshop/content/333640`
