# Rules 与处理流水线

更新日期：2026-07-14

本文档说明自动拾取、拆解、购买、出售当前怎么判定。规则和状态都写在 mod 外部文件，不向游戏对象添加 Qud Autopilot 自定义持久状态。

## 外部文件

| 文件 | 用途 |
|---|---|
| `Local/QudAutopilot/rules/autoget.json` | 高级拾取/区域拾取/原版 autoget 规则，`action=pickup`。 |
| `Local/QudAutopilot/rules/disassemble.json` | 旧拆解规则的迁移/恢复证据；当前 selector 不读取它来扩大范围。 |
| `Local/QudAutopilot/rules/sell.json` | 高级出售规则，`action=sell`。 |
| `Local/QudAutopilot/rules/buy.json` | 高级购买规则，`action=buy`。 |
| `Local/QudAutopilot/rules/unload.json` | 卸载 ammo/cell 规则。 |
| `Local/QudAutopilot/rules/charge.json` | 充能/换 cell 规则。 |
| `Local/QudAutopilot/rules/liquids.json` | 液体整理规则。 |
| `Local/QudAutopilot/state/automation_settings.json` | 菜单里的简化规则和功能开关。 |
| `Local/QudAutopilot/state/profile.json` | 当前规则 profile。 |
| `Local/QudAutopilot/state/<GameID>/important_targets.json` | 仅属于该原版存档 ID 的外部索引。 |

这里的 `Local` 由游戏运行时的 `DataManager.LocalPath("QudAutopilot")` 解析，不是 Mod 安装目录。`Config/rules` 只保留随包发布的只读模板：物品 action 文件没有启用的个人规则，`liquids.json` 保留文档化的保守手动默认值；`../Config/README.zh-CN.md` 指向实际位置。

运行时配置先经过严格 schema：重复/未知字段、错误类型、越界值、重复 rule ID、未知 action、空 action 或无有效约束都会使整份相关配置 fail closed。一次 preview/run 捕获同一个 immutable snapshot；同一 request 的 settings 与追加的简化 rules 来自同一发布代，不在途中拼接两个版本。菜单编辑只修改深拷贝，写入前继续验证来源 SHA；稳定有效/无效 generation 都会缓存，显式 reload 可强制重新读取同大小、同 mtime 的外部编辑。坏主文件不会自动用 LKG 或宽松默认值继续执行。LKG 只用于诊断和玩家明确恢复；primary 成功但 LKG 刷新失败时，返回值仍如实表示 primary 已提交并记录 warning。

旧文件迁移按 target 独立处理：先分类并验证当前来源/目标；有效 Local 权威，无效 Local 原字节保留并只暂停自身；target 缺失时才为 known packaged/default 初始化，或为用户修改 legacy 建立并验证内容寻址 backup。一个文件的 schema、backup、write 或 report 失败不封锁无关文件。玩家确认绑定当前 review-ready 集合的精确 fingerprint；写入前复核来源。若来源漂移，本轮保留 legacy 原位并 fail/withhold，强制重新分析/审阅；下一轮批准前再建立对应精确 backup。Completion marker 只作诊断。旧验证记录只进 history，旧日志只进 archive，空的全局 important-target state 不会被分配给任意 GameID，combat/protected-storage 不激活。

全局 Options 只保留 XML 中真实注册的 10 项；Watervine pass-by 和 blocked-path 过滤各自独立、默认关闭，与默认开启的 external log dedup 分离。Beta 阶段 `Write debug log entries` 和 `Mirror log entries to Player.log` 均保留且 fresh install 默认开启，直到 Autoget/交易实机矩阵完成。其他自动化开关统一由 settings v3 和主菜单管理；fresh install 的 autoget hook、液体容器拾取、自动装弹、Mass Psychometry、Auto-dig、远处 hostile 忽略、Autoexplore prep、Auto Charge、Tidy、journal 与交易服务均为 opt-in。只读 Wiki/markers/cooking hints 和 stop-reason message 保持开启。现有严格有效 Local 设置不被新默认覆盖。

v3 交易字段默认为 `hideEmptyTradeConversationOption=false`、`bulkVendorServices=false`、`confirmBulkVendorServicesPrice=true`。v1/v2 来源会先按来源版本和 SHA-256 写逐字节精确 backup、重验来源，再经正常 validated atomic writer 保存；schema upgrade 不新写独立迁移报告。严格 schema 不接受把一部分 v3 字段塞进 v2。历史 legacy Options 只在每个进程中做一次 best-effort 只读诊断：记录过去的 autoget hook、pickup 后拆解和 scrap-key 标准化值，但不修改 external settings、旧报告或运行 gate。

拆解策略另有一次性迁移。首次运行先把当前 `automation_settings.json` 与 `rules/disassemble.json` 逐字节复制到 `backups/disassembly-policy-v1/` 的内容寻址文件并重验 SHA。只把当前 profile 中 enabled、`action=disassemble`、且 match 仅含非空 `blueprintEquals` 的旧规则导入 settings exact Blueprint allowlist；模糊、contains、parts、tags、bits、tier、其他约束、其他 profile/action 都跳过。旧规则文件不改。settings 成功提交后才写 `migration/disassembly-policy-v1.json`，防止玩家后来主动删除 allowlist 项时再次导入；备份/来源漂移、无效规则文件或 marker 校验失败时不猜测迁移。

标准 Scrap 是固定产品类别，不依赖用户 allowlist。运行时 settings generation 缺失或无效时，自动链仍可处理通过完整硬保护的标准 Scrap；非标准物品绝不从无效配置获得许可。手动 Preview/Run 仍要求完整 safety/settings context。

## 高级规则

示例：

```json
{
  "id": "low_tier_rifles_to_pickup",
  "enabled": true,
  "profiles": ["tinker"],
  "action": "pickup",
  "match": {
    "blueprintEquals": ["Desert Rifle"],
    "blueprintContains": ["Rifle"],
    "nameContains": ["rifle"],
    "nameFuzzy": ["rifles"],
    "partsAny": ["MissileWeapon", "TinkerItem"],
    "tagsOrPropertiesAny": ["Metal"],
    "bitsAny": ["A", "B", "C"],
    "bitsAll": ["A", "B"],
    "minTier": 0,
    "maxTier": 2,
    "maxHighestBitTier": 4
  }
}
```

匹配语义：

- 同一字段内是 OR。
- 不同字段之间是 AND。
- 空字段不限制。
- `enabled=false` 跳过。
- `profiles` 为空表示所有 profile 生效；非空时必须包含当前 profile。
- `action` 必须等于当前模块动作。
- `maxHighestBitTier` 是通用规则引擎保留的匹配约束；当前自动拆解 selector 不读取它。

常用事实：

- blueprint：`item.Blueprint`
- 名字：clean display name、base display name、identified/unidentified 变体
- part：`item.HasPart(name)`
- tag/property：`item.HasTagOrProperty(name)`
- bits：`TinkerItem.Bits`
- tier：`item.GetTechTier()`
- 诊断：weight、value、parts 样本、bits、highest bit tier

## 简化规则

拾取和交易的简化规则从菜单编辑，写到 `automation_settings.json`。它不会覆盖对应高级 JSON，而是追加运行时规则。

玩家可填：

- `blueprint`：精确 blueprint id。带空格的 id 用英文逗号分隔，例如 `Desert Rifle, Laser Pistol`。
- `bits`：tinker bits，支持空格或逗号，例如 `A B C`。
- `tier`：空白不限；`2` 表示最高 tier 2；`1-3` 表示 tier 1 到 3。

语义：

- 非空字段之间是 AND。
- 同一字段多个值是 OR。
- 只填 tier 很宽，不建议单独用于拾取/交易。
- pickup 另有 `PickupLiquidContainers`。

拆解是例外：菜单只编辑 `disassemble.whitelist.blueprint` 的 exact runtime Blueprint。标准 Scrap 不需要条目；旧 settings 中的 bits/tier/`MaxHighestBitTier` 字段只为 schema/恢复兼容保留，不参与 selector。

目前只有白名单。拾取的 deny 仍用 `autoget.json` 顶层 `deny`。

## 共同安全层

规则只回答“是否想处理”。真正执行前还会经过安全层：

- 默认不向存档添加 Qud Autopilot object、part、effect、ability、quest、game/player system 或 blueprint；不以临时 `AddPart`/`RequirePart`、pathability、faction reputation 或 NPC feeling 修改模拟自动化。
- 游戏对象事务遵循“必要资格检查 → 一次原版 action/API → 最小最终状态观察 → 首错停批 → 准确 partial 报告”。不重复提交，不直接写 Count、socket、liquid composition、energy 或 holder 来伪造强回滚。
- 配置文件使用更严格的单文件原子写、精确 backup、来源 SHA 与冲突保护；它和允许保留 vanilla partial 的对象事务不是同一边界。
- 有效 Local target 权威；无效 Local 原字节保留并只暂停自身。迁移逐文件幂等，一个文件失败不封锁其他模块，completion marker 只作诊断。
- 未知配置、液体、API 形状和 Harmony target 都以无自动化结束，不猜测放行。Loaded-scope footprint scan 不能替代物理移除存档矩阵。

- 同一个同步顶层 request 显式捕获一份 `SafetyContext`，固定 actor、功能 gate、settings generation、安全模式和 hostile 观察；安全模式最多扫描一次 hostile。
- 对象有效性、holder、topology、当前阈值和原版 action 必需条件仍会在逐项提交前重新验证；OngoingAction 每个真实 `Continue()`/turn 建立新 request，不跨回合沿用旧 hostile 结论。

- 功能开关必须开启。
- 安全模式下会检查可见 hostile。
- 当前 profile 必须匹配。
- actor、item 必须有效、真实。
- important、任务保护、owned、creature、stasis、temporary 默认跳过。
- 容器内物品默认跳过。
- 玩家刚丢下物默认跳过，除非开启 `PickupPlayerDropped`。
- 超重策略会在 pickup/buy 前检查。
- 执行前会二次确认对象仍有效。
- Trade UI 只选择，不确认 `Offer`。

## 模块流水线

| 模块 | 扫描范围 | 规则 | 执行 |
|---|---|---|---|
| 附近拾取 | 当前格和相邻格 | `pickup` | 单步 AutoAct；通过原版可交互 topology 后，每 callback 最多一次 `TakeObject`。 |
| 区域拾取 | 当前 zone 地上对象 | `pickup` | 单目标/单缓存路径 AutoAct；每 callback 只移动、开门或拾取一次，显式禁用 digging，不加 beacon part。 |
| 原版 autoget hook | 玩家 autoexplore object 的 item-event return 边界 | `pickup` | 单一无 by-ref Postfix 只增减事件中的 `Autoget` 偏好且不改原版事件返回值；fresh `CanAutoget=false` 永远优先，deny 不影响其他命令。 |
| 自动拆解 | 原版 Took/Autoexplore 候选；手动为玩家直接背包 | 标准 Scrap 或 settings exact Blueprint allowlist | 原版 `Automatically disassemble scrap` 控制自动路径；Qud Autopilot 只替换 `ConsiderScrap` 成员判定，最终仍为原版 `InventoryActionEvent(..., DisassembleAll)`。 |
| 出售 | 玩家直接背包 / Trade UI 玩家侧 | `sell` | Trade UI 内设置选择数量，不自动成交。 |
| 购买 | Trade UI 商人侧 | `buy` | Trade UI 内设置选择数量，不自动成交。 |
| Zone Trade | 当前 zone 商人直接库存 | `buy`/浏览过滤 | 选择商人后打开原版 Trade UI。 |
| 空交易入口过滤 | 玩家与非队友商人的对话交易能力 | settings v3 toggle | 只把原版 `CanTrade=true` 且商人没有任何逐项 `ValidForTrade` 物品的结果收紧为 false；异常 fail-open。 |
| 商人批量服务 | 现代 TradeScreen；玩家可见持有树 | settings v3 toggles + 原版能力/价格 | 先 preview/总价确认，再逐项提交原版维修或充能；可部分完成。 |
| Charge | 玩家直接背包和装备中的单件 socket 目标；replacement 来自直接背包 | `charge` | 手动 Run 逐项处理规划候选；Auto Charge 每回合最多一个原版 Replace Cell action。stack `Count` 只作为候选容量，最终按最小 socket 结果结算。 |
| 弹出弹药 / 弹出电池 | 玩家直接背包和规则明确允许的装备 | `unload_ammo` / `unload_cell` / `unload_equipped_container` | 两个独立菜单入口，各自 preview + Yes/No 确认。任意目标或内部 payload 含非空液体即硬跳过；ammo 走原版 inventory action，cell 走原版 `AttemptRemoveCell` 子事务。 |
| 液体整理 | 玩家直接背包和装备 | 固定 18-ID policy + `liquids.json` exclude/reserve | 只为已分类普通原版纯液体建立 transfer；每笔一次原版 `MixWith`，失败报告 possible-partial 并首错停批，无字段回滚或进程锁。 |
| Safe Stack | 玩家直接背包 | 无 | 每个重新验证的 source 最多一次原版 `CheckStack`；逐次核对总单位和 stack reduction。 |
| Tidy Pack | 玩家直接背包和装备 | liquids + safe stack | 子菜单只有 rest-only toggle、Run 和 Back。手动入口始终可用；有效 `r`/`r+`/`z` 休息可在下一空闲 PlayerTurn 排队一次。Zone change 和 pickup 不触发。先执行 known-safe liquid，再独立运行排除液体对象的原版 restacking。 |
| 手动 bump Auto-dig | 相邻目标格 + 玩家直接背包 | settings `autoDigging` + 原版 `Dig on move` | 第一次符合条件的玩家手动 bump 只调用原版 `AutoEquip` 并截断 Move；下一次 bump 原样进入 vanilla `GameObject.Move`/Combat/Drill 链。不自动换回。 |
| Local Wiki / Structured Preview | 当前 action target、picker target 或 preview target | 总开关 + 默认关闭的未鉴定 spoiler toggle | action creation、handler 和 final renderer 三层重验；未鉴定 root 和 nested object 脱敏，显式授权时标记 `[SPOILER]`。 |
| Mass Psychometry | 玩家可见的直接背包 | actor-specific 原版 action + epistemic/Sifrah/复杂度/exact recipe 语义 | 只从原版 ability list 的 ability command 进入；物品 action 保持原版单件。批量路径为预飞 N→首次确认→恰一次原版 Activate→重新规划→集合变化才二次确认→逐项重验并提交原版 recipe state。 |

## 关键边界

### 拾取

- 默认不拾取 owned、important、容器内物品、玩家刚丢下物、生物。
- `OverweightAllowance=0` 表示不超重；`0.1` 表示允许超过最大负重 10%。
- fresh install 不自动拾取液体容器；玩家显式开启后仍受 owned/important/超重等过滤。
- `PickupPlayerDropped` 只放宽玩家主动确认的 Nearby/Zone Pickup，不改变 vanilla autoget 或 autoexplore prep 的 `DroppedByPlayer` veto；允许时每条候选明确标为 `[player-dropped: explicit pickup consent]`。
- `AutoexploreObjectEvent.Check`、`CheckForAdjacent` 与 `GetAdjacentAction` 均由原版按 actor→item→读取 `Command/AllowRetry` 的顺序执行。Qud Autopilot 只在 `GameObject.HandleEvent(AutoexploreObjectEvent)` 的 exact item return 后提交本地规则结果，不再 patch 三个决策方法，也不构造 `ref/out` Harmony target。
- preview 和 action 使用同一个已验证 rules snapshot；执行前只重新验证对象、topology、capability 和负重，不在途中读取新规则扩大候选。
- max carry 不可用、配置数值非法或查询异常时停止，不能把未知负重当作无限容量。
- Qud Autopilot 自建的 pickup 后同步批量链已退役。原版 `TookEvent/Autoexplore -> WantToDisassemble` 链仍可在原版自动开关开启时触发自动拆解。

### 拆解

- `Options.AutoDisassembleScrap` 是自动路径唯一总开关。模块关闭时完全让步给原版；模块开启时，标准 Scrap 无需规则，非标准物品只接受 external settings exact runtime Blueprint allowlist。
- “标准 Scrap”按 XML merge 完成后的 runtime `Scrap` tag/property 判定，不额外猜测 vanilla 来源。因此 Workshop `1440350071` Auto Disassemble Rifles 开启时给 Desert Rifle 添加的 Scrap property 会使步枪进入标准 Scrap 类别；关闭该 Workshop 后则恢复为需要 exact Blueprint。这个变化属于该 Workshop 的显式 XML 产品语义。
- 旧 bits/tier/`MaxHighestBitTier`、高级 `disassemble.json` 和 vanilla `ScrapToggle` / Treat as Scrap 不扩大范围。
- 游戏内只允许从玩家直接背包中的当前合格物品新增 exact Blueprint；管理页仅删除/清空已有条目，不提供任意文本新增。外部 JSON 仍可人工编辑，但不能覆盖下一条运行时硬保护。
- equipped、implanted、important、QuestItem/特殊、owned、未鉴定、creature、stasis、含液体、含普通/ammo/socket payload、玩家制作/maker mark、无 `TinkerItem`、原版拒绝或需确认的物品硬跳过；allowlist 无权覆盖。
- 手动 Preview/Run 和原版自动链共享同一 hard selector。交互/报告路径在本地规则接受后还会经过 fully patched `ConsiderScrap`，因此 Sundries 等 postfix 可以继续收窄但不能扩大范围。Run 对 direct holder 和 live safety 再验证，然后每件只调用一次原版 `DisassembleAll`。

### 交易

- 出售默认跳过装备、植入物、important、任务物、未读书、未学 data disk、非空液体容器。
- 买入/卖出都只选择候选，最终成交由玩家确认。
- `ReserveWaterDrams` 当前主要用于报告和人工确认，不自动强制成交。
- D-07 入口过滤只运行于玩家 actor、非玩家队友的最终商人对象，并且只收紧原版已经返回 `true` 的 `CanTrade`。它尊重原版 `AllowTradeWithNoInventoryEvent`，否则逐件调用 Trade 模式下的 `TradeUI.ValidForTrade`；探测不调用会建立选择或标记 `Seen` 的列表 API。任何未知异常均 fail-open，保留原版结果。Workshop `3395418832` 启用时整条过滤让步。
- D-08 只向现代 TradeScreen 添加 `Repair all` / `Recharge all` UI 入口，不 patch 单件物品菜单。遍历范围是玩家可见持有树：直接背包、装备和嵌套可见容器；引用去重，并有深度/对象数上限。隐藏 inventory、自然/默认身体对象、已植入义体及执行时不再由玩家持有的对象不进入提交。
- 稀有液体从 D-08 的代码候选域完全排除：只做排除判定，不进入可服务对象、可充能部件枚举、估价、收费或转换。批量服务不复用可由配置扩大的液体列表，也不会以未知液体作“最佳努力”处理。
- Preview 固定候选数和估算总价；若 `confirmBulkVendorServicesPrice=true`，执行前进行一次总价确认。维修 preview/execution 直接调用原版 `IsRepairableBy` 并接受其 vanilla repair-cost cache。Run 对每项重验当前商人、持有关系、能力、对象状态和原版价格，然后沿用原版相同的支付、堆叠、充能和维修事件链顺序提交。它不承诺整批回滚：余额不足在下一项付款前停，异常首错停批，并报告 completed/skipped/failed、实际费用和 possible-partial 状态。
- Workshop `3424547553` 的同类批量服务启用时，D-08 UI 入口让步，避免重复按钮和双重执行。D-07/D-08 都只写运行时 UI/判定和原版交易结果，不向存档挂 Qud Autopilot 自定义对象。
- 交易对话、价格、余额不足、异常、嵌套容器、UI refresh 与 Workshop 共存矩阵见 `Validation.zh-CN.md`；当前不得因静态实现完成而删减。

### 液体/Tidy Pack

- 固定候选为 18 种普通原版纯液体：`algae/asphalt/blood/cider/gel/goo/honey/ink/oil/ooze/putrid/salt/sap/slime/sludge/water/wax/wine`。每个 ID 还必须解析为当前本体程序集中的预期原版 liquid type；同名 mod replacement 失败。
- `acid/lava/neutronflux/warmstatic` 四种危险液体和 `brainbrine/cloning/convalessence/proteangunk/sunslag` 五种特殊液体不在候选表；mixed、unknown、新 vanilla 与 mod liquid 同样在 group/preview/transaction 前跳过。配置不能放开这些边界。
- v1 `includeLiquids` 继续解析但运行时忽略；固定 18 种默认启用，`excludeLiquids` 可逐项 opt-out。`reserveDrams` 保留，发布默认 water reserve 为 64。Preview 与 Run 使用相同 source/target 角色建立可执行计划；socketed 和 functional 对象只记录 skip，不增加 Preview 的 planned transfer/dram，松脱原版液体电池只可作为 target。
- 调用方不预先 `Split`；每笔只调用一次原版 `LiquidVolume.MixWith(... Amount, UseTempSplit:false)`。source 只允许普通原版液体容器；target 允许普通容器或松脱的原版 liquid-fueled cell。cell 永不作 source；socketed cell 执行跳过，旧 `includeSocketedCells=true` 最多让它进入 preview。带自定义/功能性 liquid handler 的对象不执行。
- 每笔在原版 collection veto 后重验必要 live state，并核验 volume/composition 结果。false、异常、veto、state drift 或后置不符时停止整个 liquid 批次、报告 `possible-partial` 并保留原版状态；不恢复字段、不手写逆事务、不锁死后续运行。
- Safe Stack 排除 data disk、未识别 artifact、液体容器、普通容器、有 cell 的物品；它不直接改 Count，只调用原版 `CheckStack`。本体 `CheckStack` 自身仍可能 partial/non-conserving，mod 只检测后停批并报告，不手写回滚。因为液体对象已硬排除，liquid step blocked 后本次 Tidy 仍可独立运行 Safe Stack。
- Tidy 子菜单固定为 `Auto tidy after rest`、`Run tidy pack`、`Back`。手动 Run 不读自动 toggle。
- 自动调度仅识别 exact AutoAct setting `r`、`r+`、`z`；玩家必须在同一休息会话内完成至少一次 `GameObject.PassTurn`。正常结束或此后手动取消可入队；普通 Wait、Wait N、Make Camp、zone change 和 pickup 都不算。
- `AutoAct.CheckHostileInterrupt`、明确的 threat/hostile interrupt，以及休息中玩家成功承受正数伤害会取消本次 reason。零伤害、他人受伤和普通手动取消不误删，也不会在战斗后补跑。
- 下一 `XRLCore.PlayerTurn` 在自动化调用前清除 pending，最多尝试一次；只在 playable 且 AutoAct 空闲时提交。toggle off、非 playable、busy、settings/safety gate、异常或无变化都不会延迟重放。状态绑定 live `XRLGame` + vanilla GameID，只存在进程内。
- JSON key `AutoTidyAfterZoneOrRest` 仅为已有 v2/v3 Local 兼容保留，当前 getter/setter 和运行时语义是 rest-only。更早的 `autoTidyAfterPickup` 只作迁移输入，不能开启自动 Tidy。

18-ID policy 已通过静态验证。`9acda73` 已在真实游戏中编译并加载包含三按钮/rest-only 实现的 66 个脚本，随后成功保存且 Qud Autopilot Warn/Error 为 0；该会话未执行 Tidy Run/rest，因此行为仍须按 `Validation.zh-CN.md` 人工验证。其后的发布收口候选尚未编译或实机。

### 手动 bump Auto-dig

- 旧 `CommandEvent` 路由没有可靠的“玩家正在 bump 哪个相邻格”上下文，已经从自动挖掘路径删除。当前只包装 `XRLCore.PlayerTurn` 内当前 DLL 的 exact `GameObject.Move(string, ... 18 args)` call：静态 IL 核对必须恰有 12 个；只替换前 10 个直接玩家移动 call，最后 2 个 `CmdAttackNearest` 路径保持原版。overload 或数量漂移、反射失败、transpiler 异常都会整组返回原 IL，fail-open 为纯 vanilla 行为。
- wrapper 只处理默认参数形状的玩家水平移动；总开关/auto-dig 开关、FeatureGate、原版 `Options.DigOnMove` 必须开启，且 `AutoAct.Action`、`AutoAct.Attacking`、`AutoAct.IsActive()` 均为空/false，玩家尚无原版 `Digging` part。AutoMove、Confused movement、AutoAct、autoexplore 与 `CmdAttackNearest` 因 call-site/参数/状态边界不命中。
- 目标必须是相邻格；格内任何 creature 或 `Door` 都立即拒绝，且至少有一个对象同时满足 `IsWall()`、`IsDiggable()`、`ConsiderSolidFor(player)`。第一次 bump 不预调 `OkayToDamage`，避免与第二次真正攻击时的 vanilla 检查形成双事件。
- 工具只从 direct inventory 选择，不从装备、嵌套容器或其他 holder 借用。它必须 valid、非 `HiddenInInventory`、epistemic status 2，并同时包含原版 `MeleeWeapon`、`DiggingTool`、`Drill`；`Drill.IsReady(UseCharge:false, IgnoreSubject:true)` 必须成功。此处 `UseCharge:false` 只用于不消耗电量的资格观察，实际 Drill 消耗留给第二次 bump 的原版事务。
- 第一次 bump 调用 `actor.AutoEquip(tool, Forced:false, ForceHeld:true, Silent:false)`。从调用开始便无条件截断该次 Move：返回 true 时由原版 `Equip Item` 动作消耗能量并提示再次 bump；返回 false、异常、failure reporter、Info/player message/Debug 任一异常也不在同一输入中继续移动或攻击。它不手写装备槽、不恢复原武器，也不补偿原版或其他 mod 已形成的 partial equipment state。
- 下一次 bump 时，合法的 vanilla 装备已经提供原版 `Digging`，wrapper 直接让步，完整执行 `GameObject.Move -> Combat.AttackObject -> BeginAttack -> PerformMeleeAttack/Drill`。墙的伤害许可、敌对后果、能量、电池、EMP、损坏、HitsRequired 和 penetration 都只由这条唯一 vanilla 链决定。
- Contextual attack spike 证明：当前没有办法在不改变对象结构/装备关系的前提下指定背包中的 unequipped tool，同时保证完整原版 BeginAttack/Combat/Drill 选择与事件链。`autoDiggingContextExperimental` 保持默认 false，生产 Auto-dig 不读取它，也没有 thread-static token、自定义 part/effect/ability 或 `PathAsBurrower` patch。

### Local Wiki / Structured Preview 披露边界

- `Local wiki/XML access and item action` 是 Local Wiki 总开关。`Allow full wiki/XML for unidentified items (spoiler)` 是默认关闭的额外授权，不是总开关的替代品。
- 构建 inventory/context action 时捕获一份已验证 disclosure snapshot。执行 handler 时再捕获，最终面板渲染前再捕获；中途设置改变不能借用旧 action 授权。
- 已鉴定 root 可显示完整本地信息。未鉴定 root 在 spoiler toggle 关闭时不创建 Local Wiki action，direct handler/panel 也被最终 gate 拒绝。
- Structured Preview 使用同一政策：关闭 spoiler 时使用未鉴定名与脱敏理由，不将 blueprint、bits、parts、XML 写入列表、搜索文本、详情、报告或外部日志。已鉴定 root 中的 ammo、cell、equipped/implantee/reflected `GameObject` 各自检查 `Understood()`，不继承 root 的披露权限。
- Spoiler toggle 开启时，允许上述未鉴定信息，但 action title、panel title/body、Structured Preview 行/详情/报告及 nested object 都必须明确传播 `[SPOILER]`。
- 这一边界只约束 Qud Autopilot 自己的本地面板和 preview；其他 mod 独立注册的网络 Wiki/action 不会自动经过该 gate。

### Mass Psychometry

- 唯一批量入口是玩家从原版 ability list 主动使用的 Psychometry ability command。物品 context/action 中的 Psychometry 保持原版单件。Owner、actor、player、总开关和 `Mass psychometry prompt` 任一不匹配时 fail-open，让后续原版/其他 mod 处理；没有 Qud Autopilot 独立 Preview/Run command。
- 预飞只遍历 visible direct inventory，要求 actor-specific `Psychometry` action、epistemic status 2、当前 Sifrah/复杂度允许、exact `ActiveBlueprint ?? Blueprint`、未学 blueprint 且没有 exact known recipe。候选按对象与 exact key 去重。
- 预飞得到 `N` 后先询问玩家。No 立即结束，不触发原版 Activate。Yes 才对首个候选恰调用一次 `Psychometry.Activate`，保留 confused、ability availability/cooldown 和 Reality Distortion transit veto。
- Activate 成功后废弃预飞计划并从 live inventory 重建。重建集为空时零写入结束；identity/key 集合变化时以新 `N` 二次确认，未变化时直接继续。
- 每个候选提交前再次检查持有关系、action、epistemic/Sifrah/复杂度、exact blueprint 和 recipe 状态。Sample 建立、`MakeUnderstood()` 或 recipe 生成失败时跳过/停止并准确报告；成功只写原版 learned blueprint / known recipe 集合。
- Harmony 指定 Qud Autopilot 在自身功能启用时优先于 `Ceres_Sundries` 处理精确 command，避免双弹窗/双提交；本功能关闭时不领取 command。真实 Sundries 共存仍需游戏内验证。

### 外部日志与原版消息过滤

- `Reduce repeated log lines` 只影响 Qud Autopilot 外部日志/可选 Unity mirror，不切换 `Player.Messages.Terse`。它只折叠 exact 连续 short Info/Debug；Warn/Error/exception/force/多行/过长行不进入 dedup。
- Exact duplicate 在 `FormatLine`、复合 suppression key/临时 `List`、Recent buffer、file append 和 Unity mirror 前增加计数并返回。下一不同行才先 flush 一条 summary，再写新行；Unity/Recent/file 保持同样的可观察顺序。`[ThreadStatic]` guard 只抑制同线程递归，所有共享 session/recent/suppression/file 状态在同一 `Gate` 内串行。
- `Hide routine watervine pass-by messages` 默认关闭。Postfix 不翻转原版 `Physics.SkipInPassingBy` 已有 true；只在 blueprint ordinal exact `Watervine`、无 runtime `SeenMessage`、`IsImportant()==false`（因而 QuestItem/Storied/玩家 mark 等重要对象保留）、无 `Brain` 时改为 skip。任一对象查询异常 fail-open；Gnawed/Chiliad/Bloody 等非 exact 变体始终保留。
- `Reduce repeated blocked-path messages` 默认关闭。Transpiler 只在 `Physics.HandleEvent(ObjectEnteringCellEvent)` 中唯一 exact “The way is blocked by ” string anchor 与后续 `call`/`callvirt` opcode + 同签名 `AddPlayerMessage` 都成立时，把该 call operand 替换为 wrapper。不改指令数/堆栈形状；锚点缺失、多义、opcode 或 call 不匹配时原样返回 IL 并 fail-open。
- Blocked wrapper 只在 mover 是 `The.Player`，GameID/zone/turn 都可用，文本 ordinal 以 “The way is blocked by ” 开头时考虑折叠。键为 GameID、zone ID、player 引用、blocker 引用和 exact text；同键且距离最后一条实际显示行 `<=3` turns 才折叠，折叠尝试不延长窗口。不同 object 即使文本一样也不折叠。
- Blocker/mover 上下文用 thread-static stack-like save/restore，Harmony finalizer 在正常/异常退出时恢复外层。跨调用窗口只以 `WeakReference` 持有上一 blocker/mover，不为 process-only dedup 强留旧存档对象。两个 vanilla filter 服从总开关，Options 读取异常时全部 fail-open。
- Workshop `3395456880` 的主 pass-by 选项默认开启并使用全局 `Terse`。要验证 Qud Autopilot 的 exact routine-Watervine 策略，必须先关闭该 Workshop 选项。

### 临时 `safe-paused`

- Charge 的旧手写 cell replacement 已删除；当前执行单次原版 Replace Cell，不再固定 `safe-paused`。本体自身的 partial-failure 是公开限制，mod 只按最终 socket 报告并停止。
- 旧 display-path 自动写 note 保持不可达；正式 note 只允许默认关闭 toggle 开启后的独立 observation 路径，并保留 preview/index/cleanup。
- Liquid 不再维护进程内恢复锁；正常 known-safe 路径可执行，失败只停止当前批次并报告。Auto-dig 的 contextual attack 优化仍保持暂停；自动拆解已回归原版 Took/Autoexplore 链，不再有 Qud Autopilot pickup 后批量实现。Auto-dig 的原版 auto-equip/下一次 bump 回退已实现，不属于 `safe-paused`。

Liquid snapshot/rollback/process-lock 已由单次原版 `MixWith` + `possible-partial` + 首错停批替代；Safe Stack 独立报告。该边界不应恢复。

- enabled 规则必须有唯一非空 ID、精确已知 action 和至少一个有效 item match constraint，否则整份规则配置 fail closed 并记录文件/规则位置。

### Charge / Unload 原版边界

- Charge 在 action 前重验 understood、important、损坏/锈蚀/EMP、危险 cell、上下文、规则、兼容性和 `CanBeSlottedEvent`。不额外拆 stack、移动 cell 或收费；原版 false、异常或最终 socket 不符时不重试。
- Charge 的 materialized rule snapshot 按 path、schema kind、content SHA、profile 和 settings generation 缓存，空规则同样缓存；规则/profile/settings/显式 reload 会失效。缓存只减少重复解析、物化、分配和日志，不能改变选择顺序、动作数、能量、veto 或 partial。
- 原版 Replace Cell 可能在新 cell 安装失败时已经拆下旧 cell；Qud Autopilot 不尝试手写逆事务。详细上游报告见 `UpstreamEnergyCellReplacementBugReport.md`。
- 玩家菜单将弹药和电池拆成两个独立、执行前确认的动作；不再暴露混合 `Run unload all`。Preview 与 Run 只规划所选 payload 类型，并在 Run 中重新建立候选与逐项重验。
- 液体是不可被规则放宽的硬边界。规划和每次 action 前都会递归检查目标、弹药、电池及其可见内容；任意对象的 `LiquidVolume.Volume != 0`、LiquidVolume owner 异常、对象失效、遍历异常或过深/过大的内容树都会 fail closed。该路径从不调用液体倾倒、`MixWith` 或字段改写，因此不会清空 Magnetic Bottle、Leyline Puppeteers 或其他物品内的 neutron flux/任意液体。
- Ammo ejection 使用完整 `InventoryActionEvent.Check(..., "UnloadMagazineAmmo")`。
- Cell ejection 的无 UI API 只有原版 `EnergyCellSocket.AttemptRemoveCell` 子事务。它保留 `BeforeRemoveCell`、`CommandTakeObject`、原版能量和 cell stack 链，但不发送 Replace Cell 外层的 `BeforeReplaceCell`、`CellChangedEvent`、`AfterInventoryActionEvent`/owner-after 事件。依赖这些外层事件的 mod 需要纳入兼容测试。
- 每个手动动作一次遍历规划快照；普通 stale 只跳过，原版 false/异常或 action 后 loader/socket 未清空会停止后续候选。此前完成的原版结果不回滚，报告标明可能半提交。
- 原版 removal 允许空壳随后与同类对象合堆，使原 candidate 进入 graveyard。当前实现会在规划与 action 前跳过“直接背包已有同 Blueprint 空 loader/socket peer”的目标；未预见的 container invalid 仍保守停止，不把“原版 true + container invalid”视为成功，也不关闭原版 CheckStack。复现矩阵见 `Validation.zh-CN.md`。

## 兼容性摘要

| Mod / ID | 当前边界 |
|---|---|
| Sundries | Mass Psychometry 启用时避免双 command，关闭时让步；拆解 postfix 可继续收窄。 |
| Auto Disassemble Rifles `1440350071` | 其 runtime Scrap XML 可进入标准 Scrap；关闭后恢复 exact Blueprint 要求。 |
| `3395418832` / `3424547553` | 对应交易入口/批量服务存在时让步，避免重复 UI 和双执行。 |
| `3395456880` | 其全局 `Terse` 可能先隐藏 pass-by；验证本 Mod filter 时关闭对应选项。 |
| Auto Digging Tool `3602041641` | 它修改 player part/pathability；单独、共存和卸载必须分开验证。 |

## 人工验证

发布版不提供 test matrix、debug dump、inventory-facts、clear-log 或独立 footprint-audit 入口。测试直接使用当前格、相邻格、当前 zone 和当前 Trade UI 的真实对象，能 preview 的动作先 preview 再 run；状态、活跃矩阵和证据统一见 `Validation.zh-CN.md`。
