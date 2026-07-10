# Qud Autopilot Milestones

更新日期：2026-07-10

本文档是当前确认功能的开发清单。`[x]` 表示已经在代码或文档中完成；`[ ]` 表示仍待实现或待实测。

## Milestone 0：安全底座

- [x] 本地 mod 目录、manifest、README。
- [x] 无持久化命令路由：通过 Harmony 拦截 `CommandEvent.Send`，默认不给玩家加自定义 command listener part。
- [x] 保留旧开发存档清理壳：`QudAutopilot_CommandListener` 读档后自删。
- [x] Options：启用开关、安全模式、日志开关、Unity log mirror、命令 trace、安全扫描范围；功能开关迁移到主菜单和外部 `automation_settings.json`。
- [x] 日志模块：`Logs/QudAutopilot.log`，支持显示路径、清空、debug、Unity log mirror。
- [x] 外部配置目录：`Config/rules`、`Config/state`。
- [x] 默认 JSON 配置：`autoget.json`、`disassemble.json`、`sell.json`、`buy.json`、`unload.json`、`liquids.json`、`combat.json`、`profile.json`、`automation_settings.json`。
- [x] 存档痕迹审计：扫描玩家、库存、装备、当前区域对象、game systems 中的 `QudAutopilot` 类型/属性。
- [x] 基础安全扫描：自动化执行前扫描可见 hostile。
- [x] 进游戏实测：禁用/删除 mod 后读取并保存主存档未崩溃；日志显示当前主存档 `ModsEnabled` 为空。历史 checkpoint 可能仍保留旧启用列表，不代表当前主存档失败。
- [x] `Prepare Uninstall` 命令：执行审计并给出删除 mod 前提示；当前默认模块无持久化清理项。

## Milestone 1：规则引擎和物品事实

- [x] 规则加载器：按 action 过滤 `pickup`、`disassemble`、`sell`、`buy`。
- [x] 匹配 blueprint 精确/包含。
- [x] 匹配显示名包含。
- [x] 匹配 part、tag/property。
- [x] 匹配 tinker bits：`bitsAny`、`bitsAll`。
- [x] 匹配 tier：`minTier`、`maxTier`。
- [x] 匹配最高 bit tier：`maxHighestBitTier`，用于避免拆解高阶 bit 物品。
- [x] 物品日志描述：名称、blueprint、tier、weight、value、bits、parts。
- [x] 共享保护判断：书籍、cookbook、随机书、村史、merchant advertisement、data disk。
- [x] 模糊搜索：`nameFuzzy`、`blueprintFuzzy`、`textFuzzy` 和 `fuzzyMaxDistance`，支持错拼、复数和短语近似匹配。
- [x] 本地化名字更强支持：`nameContains/nameFuzzy/textFuzzy` 使用 stripped/no-color 显示名、未识别显示名、base/display name 变体组成搜索文本。
- [x] 规则 profile 切换：`default`、`minimal-safe`、`tinker`、`rifle-looter`、`merchant-run`，状态保存在外部 `profile.json`。
- [x] 游戏内规则编辑 UI：`QudAutopilot_RuleEditor` 从背包/装备/地上物品创建 pickup allow/deny、sell、disassemble 外部 JSON 规则。
- [x] 简化规则菜单：pickup/disassemble/buy/sell 支持 blueprint、bits、tier 白名单，写入外部 `automation_settings.json`。
- [x] 全 blueprint 模拟入口已撤下：批量临时创建对象风险和卡顿不适合作为常规测试；改用真实上下文 preview。

## Milestone 2：自动拆解

- [x] 手动拆解预览：按 `disassemble.json` 列出候选和跳过原因。
- [x] 手动拆解执行：走原版 `InventoryActionEvent.Check(..., "DisassembleAll")`。
- [x] 安全保护：跳过装备、植入物、重要物、任务物、不可拆解物、非真实物。
- [x] bit/name/id/category/tier/part 规则基础可用。
- [x] 拆解收益预览：候选列表显示 item bits、blueprint bit cost、item mod profile，并汇总预计 bits。
- [x] 自动拆解触发：无敌人、安全空闲时可选执行。
- [x] 拆解过程逐步中断：safe mode 下每件物品提交前重新检查敌人/危险状态。
- [x] Robot limb / modded item scrap 归一策略：Harmony patch 原版 `Tinkering_Disassemble.ToggleKey`，robot limb 归一，modded item 去掉 mod profile 后缀。
- [x] 简化拆解保护：最高 bit tier 全局拆解策略、默认跳过检测到的玩家制作/带 makers mark 物品。

## Milestone 3：自动拾取和区域拾荒

- [x] 附近拾取预览：当前格和相邻格。
- [x] 附近拾取执行：按 `autoget.json` 规则拾取。
- [x] 区域拾取预览：扫描当前 zone。
- [x] 区域拾取执行：运行时 `OngoingAction` 走向可达候选，不给地上物品加 beacon part。
- [x] 区域拾取安全加固：跳过 owned、important、容器/库存内物品、玩家刚丢弃物、creature、stasis。
- [x] AutoAct 实际拾取前二次检查对象状态。
- [x] 真正 hook 原版 autoget：按 `autoget.json` pickup 规则影响 `ShouldAutoget` / `CanAutoget`，不写物品 part。
- [x] 铜线自动拾取：按 Argyve 任务阶段、长度阈值、`Never/With Quest/Always` 选项控制。
- [x] per-blueprint allow/deny UI：规则编辑器可向 `autoget.json` 的 `rules` / `deny` 写入 blueprint 精确匹配规则。
- [x] 区域战利品 UI：按重量、价值、价值/重量、bits、距离排序选择。
- [x] 基地/临时箱保护：记住玩家近期使用过的储物容器，避免自动拿回。
- [x] 拾取策略菜单：玩家掉落物开关、液体容器拾取开关、超重比例策略。

## Milestone 4：装弹、卸弹、弹药和电池

- [x] 手动装弹预览。
- [x] 手动装弹执行：走原版 `CommandReloadEvent`。
- [x] 反应式装弹：空枪射击时可自动 reload。
- [x] 卸载弹药/电池预览：扫描未装备背包物品。
- [x] 卸载弹药/电池执行：卸 `MagazineAmmoLoader` ammo 和 `EnergyCellSocket` cell。
- [x] `Unload All` 规则过滤：通过 `unload.json` 的 `unload_ammo` / `unload_cell` 只卸指定 ammo/cell 类型。
- [x] 装备白名单：通过 `unload_equipped_container` 规则允许处理匹配的已装备备用武器/装置。
- [x] 低弹药/低电量提醒：reload preview 报告装备武器 ammo/cell 百分比，低于 25% 标记 `LOW`。
- [x] 自动充能/换电池规则。
- [x] 弹药回收辅助已撤销：用户确认该功能影响游戏平衡，不再实现或暴露入口。

## Milestone 5：库存、出售和交易

- [x] 自动出售预览：按 `sell.json` 列出待售候选、跳过原因、总重量、基础价值。
- [x] 默认 `sell.json` 示例规则，全部默认关闭。
- [x] 库存建议器：列出最重候选和最低基础 value/weight 候选。
- [x] 交易/出售保护：跳过装备、植入物、important、任务/NoTrade/WontSell、非空液体容器、书籍/data disk。
- [x] Trade UI 执行版：`QudAutopilot_RunSell` 在交易界面把待售候选加入出售清单，不自动确认交易。
- [ ] Trade UI 进游戏实测：绑定 Trade 层命令后确认选中数量、totals 刷新、退出交易后状态正常。
- [x] 待售标记：规则编辑器可把选中物品 blueprint 写入 `sell.json`，作为当前 profile 的外部 JSON 待售标记，不写存档自定义 property。
- [x] `Drop/Keep Advisor` 增强：重复物品、bits、sell/disassemble 规则命中、value/weight、推荐动作标签。
- [x] Safe Stack：手动预览/执行，保守堆叠普通物品，排除 data disk、未识别 artifact、液体容器、普通容器、有 cell 的物品。
- [x] Zone Trade：当前 zone 商人库存汇总浏览，排除同伴、奴隶/临时友军、玩家拥有生物、玩家容器和非商人库存；选择物品/商人后打开对应原版 Trade UI，不创建虚拟物品。
- [x] Trade UI 出售诊断：`Vendor Junk` 执行报告记录 trader、TradeScreen 类型、交易列表规模、执行前后 selected total、选择后端和 refresh attempts，方便实测 totals 刷新。
- [x] 快速滚动/过滤/排序 UI：结构化 preview 覆盖库存/待售/拆解/库存建议候选过滤和排序；Zone Trade 覆盖当前 zone 商人库存排序与选择，减少库存和交易滚动。
- [x] 自动购买选择：当前 Trade UI 商人侧按 `buy.json` 和简化 buy 白名单选择候选，不自动确认交易。
- [x] 买入策略菜单：buy whitelist、买入超重比例、保留水量提示。
- [ ] Trade UI 买入进游戏实测：确认商人侧选择数量、totals 刷新、退出交易后状态正常。

## Milestone 6：液体整理

- [x] 一键集中纯液体：`QudAutopilot_PreviewLiquids` / `QudAutopilot_RunLiquids`。
- [x] 液体分组：`water`、`blood`、`oil`、`honey`、`cider`、`acid`、`lava`、`other`。
- [x] Reserve 规则：`liquids.json` 的 `reserveDrams` 按液体/分组保留指定 drams。
- [x] 容器评分：容量、穿戴减重、suspensor、容器重量、auto-collect 降权、危险液体兼容性。
- [x] 液体电池补充：`LiquidFueledEnergyCell` 按兼容液体优先补充，biodynamic/blood 类 cell 走同一兼容规则。
- [x] 排除危险液体：默认排除 neutron flux；非纯液体/未知混合物/危险混合物不处理。
- [x] 排除任务/重要容器。
- [x] 输出摘要，不刷屏：执行只发摘要消息，完整明细写日志/预览弹窗。

## Milestone 7：信息增强、标记、本地 Wiki

- [x] 未读书籍标记：运行时 display-name patch 标记 unread，不给书添加自定义 part。
- [x] 未学 data disk 标记：运行时 display-name patch 标记 unlearned，不给 data disk 添加自定义 part。
- [x] 空/满容器显示：已撤下，避免和原版容器状态重复。
- [x] 低电量 cell 显示：运行时 `EnergyCell` display-name patch 标记低于 25% 的 cell。
- [x] 本地 XML / blueprint 面板：`QudAutopilot_BlueprintPanel`，从玩家、背包/装备和当前格物品中选择对象。
- [x] Look / item description 中增加本地 XML/Wiki 按钮。
- [x] 显示 blueprint id、继承链、parts、tags/properties、tier、bits、value/weight、液体容量、ammo/cell 信息。
- [x] 增强物品信息：武器 PV/damage/range、弹匣容量、ammo type、charge/use 次数。
- [x] 重要目标提醒：传奇、水仪式 NPC、商人、任务对象、稳定 trainer 信号、会补货商人；运行时 display-name patch，不给 NPC 添加自定义 part/effect/property。
- [x] 重要目标 journal note 可选模块，默认关闭；只写原版 map note，并提供 Qud Autopilot notes 清理入口。
- [x] 批量 Psychometry 预览/执行：手动命令学习原版 tinker recipe，不添加 Qud Autopilot 自定义持久化 part。
- [x] 烹饪界面食材效果提示：运行时 patch campfire ingredient picker，不给食材或玩家写自定义存档状态。

## Milestone 8：自动探索、位置和挖掘

- [x] Autoexplore+ 风格中断规则：远处低威胁、未追击敌人不打断。
- [x] 自动探索停止原因日志/提示。
- [x] 自动探索前整理：安全装弹、拾取白名单、轻量库存提示。
- [x] 自动挖掘安全暂停：已保留 carried Drill 工具检测和日志。
- [x] 自动挖掘不默认给玩家/武器添加持久化 part，也不再临时授予原版 `Digging` part。
- [ ] 自动挖掘直接动作：玩家撞墙时读取背包挖掘工具，对目标墙执行一次等价挖掘动作并耗费一回合。
- [x] 自动位置 note：原版 journal note，可选，默认关闭。
- [x] 位置 note 清理命令。
- [x] Parasang 9 宫格区域标记，用于位置 note 和区域拾荒提示。

## Milestone 9：自动战斗和技能规则（暂缓，待进游戏测试后再推进）

用户要求 Milestone 9 暂时不做，先等现有功能进游戏测试反馈。

- [ ] 一步自动战斗：只执行单个安全动作。
- [ ] 近战最近敌人。
- [ ] 射击最近安全敌人。
- [ ] 空枪时自动装弹。
- [ ] 安全移动一步接近目标。
- [ ] 技能规则 JSON：HP、敌人数量、距离、cooldown、charge、弹药、目标类型。
- [ ] 友军误伤检查。
- [ ] 危险地形/异常状态检查。
- [ ] 自动战斗解释日志：为什么选择/拒绝某个动作。
- [ ] 默认禁止连续托管战斗。

## Milestone 10：UI、体验和调试

- [x] 统一命令菜单：`QudAutopilot_OpenMenu`。
- [x] 分组子菜单：Status/config、Pickup、Disassembly、Trade、Equipment maintenance、Liquids、Information/wiki、Notes/safety、Testing/debug/uninstall。
- [x] 菜单入口包含状态、安全报告、profile 切换、规则编辑、拾取、拆解、装弹、卸载、出售预览、Trade UI 出售选择、Zone Trade、结构化 preview、库存建议、Safe Stack、液体整理、本地 blueprint 面板、位置 note、审计、卸载准备、路径/日志。
- [x] 基础 preview UI：拆解、拾取、区域拾取、装弹、卸载、出售预览和库存建议器显示游戏内弹窗列表。
- [x] 主要功能开关迁移到 Qud Autopilot 菜单；外部 `automation_settings.json` 记录当前状态，Options 只保留全局/日志/安全项。
- [x] 结构化 preview UI：可选择来源、文本过滤、排序、选择候选项查看详情，并可跳到本地 blueprint/XML 面板；覆盖库存/装备、拆解候选、待售候选和库存建议列表。
- [x] 配置路径显示/复制辅助：路径面板显示 mod/config/rules/state/log，并尝试复制到剪贴板。
- [x] 日志降噪：隐藏重复低价值消息，自动化只输出摘要。
- [x] 规则 profile 菜单：`QudAutopilot_SelectProfile` 可从统一菜单或独立快捷键切换。
- [x] Debug wish：dump 当前格、库存、交易屏幕、blueprint 信息。
- [x] Test matrix helper：报告当前地点、库存/区域测试材料、主要开关、安全状态、footprint audit 摘要和下一步手动验证建议；提供 final validation wizard 批量引导剩余非暂缓实测项；可把手动 pass/fail/blocked 结果记录到外部 `Config/state/test_matrix.json`，汇总剩余 milestone 是否已有最新 pass 证据，导出 `Logs/InGameValidationResults.md`，并可在证据齐全时安全回填三条非暂缓实测 milestone（写入前备份，Milestone 9 不动）。
- [ ] in-game test matrix：Joppa、Grit Gate、商人、液体、枪械、数据盘、modded item；已有 helper 辅助记录，仍需真实进游戏跑完并确认结果。

## Milestone 11：文档和调研

- [x] Workshop mod 功能清单：`WorkshopModSurvey.zh-CN.md`。
- [x] 2026-07-10 Workshop 对照：把 M32/QudUX/Sundries/Manage Liquids/Zone Loot/Auto Digging Tool 等与当前 Qud Autopilot 功能逐项比较，并更新后续优先级。
- [x] 开发目标文档：`DevelopmentGoals.zh-CN.md`。
- [x] Steam Community / Reddit QoL 需求归纳。
- [x] 新增订阅 mod 调研：M32's QoL、Sundries、Quick Menu、Recoverable Arrows、You Spot a Legendary、BetterTime 等。
- [x] 本轮实现后同步更新本 milestone：Trade UI `Vendor Junk` 执行版、Trade UI buy selection、简化规则菜单、撤下全 blueprint 模拟入口、基础 preview UI、`Unload All` 规则过滤、`Drop/Keep Advisor` 增强、Safe Stack、液体整理、本地 blueprint 面板、Look/item action 本地 XML 入口、fuzzy 规则、profile 切换、autoget hook、铜线、规则编辑、重要目标/位置 note、批量 Psychometry、烹饪提示、自动探索中断规则、自动探索停止原因、自动探索前整理、自动挖掘安全暂停、用户/卸载文档。
- [x] 写一份用户使用说明：如何绑定菜单键、如何编辑 JSON、如何看日志。见 `UserGuide.zh-CN.md`。
- [x] 写一份卸载说明：如何审计、如何关闭可选 journal 模块、如何删除 mod。见 `Uninstall.zh-CN.md`。
- [x] 写一份中文测试行为文档：覆盖开关隔离、功能行为、持久化和卸载验证。见 `TestPlan.zh-CN.md`。
- [x] Git 仓库卫生文档/配置：增加忽略规则，后续不跟踪本机日志、`Config/state`、`.DS_Store` 和本地构建/反编译产物。

## 当前建议顺序

1. Trade UI 出售 / Trade UI 买入 / Zone Trade / structured preview 进游戏实测。
2. 自动拾取、自动拆解、自动交易规则菜单继续降复杂度，保持 preview 与执行同源。
3. Tidy Pack 自动触发改成长间隔方案，不再每次拾取后触发；具体按每日/睡眠/切区再测试决定。
4. 自动挖掘改为无 part 的直接撞墙挖掘动作。
5. 原版 message log 降噪做成独立开关，优先处理 watervine / blocked path 等重复低价值消息。
