# Qud Autopilot 使用说明

更新日期：2026-07-10

这份文档说明如何绑定入口、编辑 JSON 规则、查看日志，以及当前各个命令的安全边界。

## 入口和按键

默认只需要绑定一个主入口：

- 命令：`QudAutopilot_OpenMenu`
- 游戏内分类：`Mod: Qud Autopilot`
- 用途：打开统一菜单，再从分组子菜单里选择拾取、拆解、交易、装弹/充能/卸载、液体整理、blueprint 面板、审计、测试和日志命令。

Trade UI 中还有一个可选快捷键：

- 命令：`QudAutopilot_RunSell`
- 游戏内分类：`Mod: Qud Autopilot`
- 用途：在原版 Trade UI 里选择待售物，不自动确认交易。

其他功能不再单独暴露成可绑定命令，统一从主菜单进入，避免占用 Key Mapping 列表。菜单当前分组为：

- `Status / config`
- `Pickup / zone loot`
- `Disassembly`
- `Trade / buy / sell`
- `Equipment maintenance`
- `Tidy pack`
- `Information / wiki`
- `Explore`
- `Notes / safety`
- `Testing / debug / uninstall`

## 配置和日志

在游戏中运行 `Show config/log paths` 可以看到并复制这些路径：

- `Config/rules/autoget.json`
- `Config/rules/disassemble.json`
- `Config/rules/sell.json`
- `Config/rules/buy.json`
- `Config/rules/unload.json`
- `Config/rules/charge.json`
- `Config/rules/liquids.json`
- `Config/rules/combat.json`
- `Config/state/automation_settings.json`
- `Config/state/profile.json`
- `Config/state/protected_storage.json`
- `Logs/QudAutopilot.log`
- `Config/state/test_matrix.json`
- `Logs/InGameValidationResults.md`

编辑 JSON 后通常不需要重启游戏；下一次执行对应命令时会重新读取规则文件。若 JSON 写错，对应模块会保守失败并把错误写入日志。

`Reduce repeated log lines` 默认开启。它只折叠短的单行 Info/Debug 精确重复消息，并写一条 `Suppressed N duplicate log line(s)` 摘要；Warn/Error、异常和多行 preview/report 不会被折叠。

## 功能开关和测试

游戏 Options 现在只保留全局开关、安全模式、消息/日志、重复日志折叠、命令 trace 和安全扫描范围。功能级开关迁移到 Qud Autopilot 主菜单，并写入外部 `Config/state/automation_settings.json`，不会写入角色存档。

常用功能开关所在位置：

- `Equipment maintenance`：自动填装、自动充电维护、反应式换电池、Mass Psychometry prompt。
- `Tidy pack`：手动整理背包，以及当前仍在重设策略的拾取后自动整理开关。
- `Information / wiki`：local wiki/XML item action 和各类 importance marker 子开关。
- `Explore`：auto digging、autoexplore prep、远距离非锁定敌人忽略策略。
- `Notes / safety`：受保护储物、重要目标、位置 note 和安全报告。

完整进游戏测试动作见 `Docs/TestPlan.zh-CN.md`。

## 规则格式

大多数物品规则使用同一套 `match` 字段：

```json
{
  "id": "example",
  "enabled": true,
  "profiles": ["tinker", "rifle-looter"],
  "match": {
    "blueprintEquals": ["Desert Rifle"],
    "blueprintContains": ["Rifle"],
    "nameContains": ["rifle"],
    "nameFuzzy": ["rifles"],
    "blueprintFuzzy": ["desrt rifle"],
    "textFuzzy": ["coper wire"],
    "fuzzyMaxDistance": 2,
    "partsAny": ["TinkerItem"],
    "tagsOrPropertiesAny": ["Metal"],
    "bitsAny": ["ABC"],
    "bitsAll": ["AB"],
    "minTier": 0,
    "maxTier": 2
  },
  "action": "pickup"
}
```

匹配规则是“写了的条件都必须满足”。同一个字段内通常是“任意一个匹配即可”。例如 `nameFuzzy=["rifles"]` 可以匹配 `rifle`，但如果同时写了 `partsAny=["TinkerItem"]`，物品也必须有 `TinkerItem` part。

`profiles` 是可选字段。不写时规则对所有 profile 生效；写了时只在当前 active profile 匹配列表内某个名字时生效。当前内置 profile：

- `default`
- `minimal-safe`
- `tinker`
- `rifle-looter`
- `merchant-run`

常用 action：

- `pickup`：用于 `autoget.json`。
- `disassemble`：用于 `disassemble.json`。
- `sell`：用于 `sell.json`。
- `buy`：用于 `buy.json`，只选择当前 Trade UI 中商人侧匹配物，不确认交易。
- `unload_ammo`、`unload_cell`、`unload_equipped_container`：用于 `unload.json`。
- `charge_target`、`charge_cell`：用于 `charge.json`。

`autoget.json` 还支持顶层 `deny` 数组。`deny` 里的规则会在 allow 规则前执行，用于阻止我们的附近拾取、区域拾取和原版 autoget hook。例如：

```json
{
  "deny": [
    {
      "id": "deny_sower_seed",
      "enabled": true,
      "profiles": ["default"],
      "match": {
        "blueprintEquals": ["Sower Seed"]
      },
      "action": "pickup"
    }
  ]
}
```

## 简化规则菜单

主菜单里的 `Pickup / zone loot`、`Disassembly`、`Trade / buy / sell` 子菜单提供简化白名单编辑。这些设置写入 `Config/state/automation_settings.json`，会追加到现有高级 JSON 规则之后；不会删除或覆盖你已经写在 `autoget.json`、`disassemble.json`、`sell.json`、`buy.json` 里的高级规则。

简化白名单只支持：

- `blueprint`：精确 blueprint id。带空格的 blueprint 建议用英文逗号分隔，例如 `Desert Rifle, Laser Pistol`。
- `bits`：tinker bits，支持空格或逗号，例如 `A B C` 或 `ABC`。
- `tier`：空白表示不限；`2` 表示最高 tier 2；`1-3` 表示 tier 1 到 3。

同一个简化白名单里，非空字段之间是 AND。也就是说同时填 `bits` 和 `tier` 时，物品必须同时满足 bits 和 tier；不会再出现“bits 命中或 tier 命中”的过宽行为。只填 `tier` 仍然很宽，测试时不建议单独使用。

拾取设置：

- `PickupPlayerDropped` 默认 false，避免刚丢下的物品又被自动捡回。打开后附近/区域拾取和 autoget hook 都可以按规则处理玩家丢下物。
- `PickupLiquidContainers` 默认 true，液体容器会作为简化拾取白名单的一部分直接处理；液体整理本身仍走 `liquids.json`。
- `OverweightAllowance` 是小数策略，`0` 表示不超重，`0.1` 表示允许超过最大负重 10%。

拆解设置：

- `MaxHighestBitTier` 是全局拆解保护，作用于高级 JSON 和简化拆解白名单。例如物品 bits 或显示 bit 标记包含 `<CC6>` / `8AA`，最高 bit tier 是 6 或 8；如果这里填 4，就不会被拆解。
- `DisassemblePlayerCrafted` 默认 false。当前检测玩家制作物品是保守 best-effort：读取 makers mark、相关 tag/property/part 和可见 creator 字段；不会给物品添加自定义标记。

交易设置：

- 买入和卖出各有一套简化白名单，支持 `blueprint/bits/tier`。
- `BuyOverweightAllowance` 是买入后允许超重比例，规则同拾取。
- `ReserveWaterDrams` 当前用于报告和人工确认提示；Qud Autopilot 不会自动确认交易，也不会强行计算最终水余额。

## 安全测试方式

全 blueprint 模拟入口已从普通菜单移除。它需要批量临时创建游戏对象，虽然会尝试立即销毁样本，但可能触发对象初始化和 part 逻辑，风险和卡顿都不值得。

当前建议只用上下文 preview 测试规则：

- `Preview nearby pickup`
- `Preview zone pickup`
- `Browse/sort zone loot`
- `Preview disassembly`
- `Preview buy candidates in Trade UI`
- `Preview vendor junk`
- `Structured preview browser`

## 游戏内规则编辑

运行 `Create rule from item` 后，可以从玩家、背包/装备、当前格和相邻格中选择一个对象，并创建：

- pickup/autoget allow by blueprint
- pickup/autoget deny by blueprint
- disassemble by blueprint
- sell by blueprint
- buy by blueprint

规则会写入外部 JSON，并限定到当前 active profile。这个编辑器不向物品、玩家或区域写入任何自定义 part/effect/property。

## 安全模式

默认启用安全模式。批处理执行前会检查可见 hostile，发现危险时拒绝执行。区域拾荒在实际拾取前也会重新检查目标状态，避免拿 owned 物、容器内物、玩家刚丢下的物品、重要物和生物。

当前默认模块不向玩家、物品、区域或存档系统写入自定义 part/effect/system/object。规则、状态和日志放在 mod 外部 JSON/日志文件中。

`Auto-disassemble after pickup` 默认关闭。开启后，只有当 Qud Autopilot 附近拾取或区域拾取实际拿到物品，并且安全模式检查通过时，才会按现有 `disassemble.json` 规则自动执行一次拆解。

`Autoexplore digs with carried tools` 当前处于安全暂停状态。旧实现会临时给玩家添加原版 `Digging` part，测试中发现这会反复授予 `Dig` activated ability，因此已经停用。

现在它只保留工具检测和日志，不再声明 `PathAsBurrower`，也不再修改 `AllowDigging`。下一步要改成“玩家撞墙时读取背包里的 `Drill` 工具并直接对目标墙执行一次原版等价挖掘/耗能”的方案，确认安全后再恢复自动挖掘效果。

`Autoexplore ignores distant non-targeting hostiles` 默认开启。它 patch 原版 `ExtraHostilePerceptionEvent.Check`：额外感官发现的 hostile 如果没有把玩家设为目标，并且距离大于 `Autoexplore hostile ignore range`，就不会打断 autoexplore。

这相当于 Autoexplore+ 的核心规则，但没有给玩家添加 listener part。被忽略的感知会写一条 debug log，方便确认是哪个 hostile 被忽略。近距离 hostile、正在追击玩家的 hostile、以及普通安全扫描仍会按原版或 Qud Autopilot 安全逻辑处理。

`Show autoexplore stop reasons` 默认开启。当额外感官 hostile 没有被 Qud Autopilot 忽略时，会写日志并显示一条简短原因，例如“正在追击玩家”或“距离在忽略阈值内”。提示有 3 秒节流，避免连续刷屏。

`Show cooking ingredient hints` 默认开启。它只 patch 原版 campfire ingredient picker 的显示文本，把 prepared ingredient 或液体的 cooked meal 效果追加到选项行里，方便做饭时少切界面。

这个烹饪提示模块只读取 `PreparedCookingIngredient` / `LiquidVolume` 的原版短描述，不修改食材、玩家或 recipe，也不写外部状态。

`Prepare before autoexplore` 默认开启。按下原版 `CmdAutoExplore` 前会做一次轻量整理：

- `Autoexplore prep reloads first`：如果装备的远程武器未准备好，先走现有 reload 模块。若 reload 命令被接受，本次 autoexplore 会取消，让这一回合只执行装弹。
- `Autoexplore prep picks up nearby allowlist`：按 `autoget.json` 的 pickup 规则拾取当前格和相邻格白名单物品。
- `Autoexplore prep shows inventory hint`：最多每 30 秒显示一次库存建议器的高优先级提示。

这个 preflight 只复用已有命令/规则/日志，不添加玩家 part，也不写自定义存档状态。

## 受保护储物容器

这个模块当前暂停，统一菜单入口已隐藏，默认也不会自动记录打开过的储物容器。

旧的外部文件 `Config/state/protected_storage.json` 即使存在，也只在保护开关被重新启用时才会参与过滤；它不写入容器对象，不属于存档内自定义内容。

## 调试 dump

`Debug dump current context` 会把这些只读信息写入 `Logs/QudAutopilot.log` 并显示裁剪后的弹窗：

- 玩家对象、当前坐标和当前 zone。
- 当前格对象。
- 背包和装备。
- 交易界面中的两侧 entries，若当前有 active Trade UI。
- 每个对象的 blueprint、继承、tier、tags、properties 和 parts 摘要。

这个命令只读运行时对象，不修改交易选择，也不写入任何自定义存档状态。

## 测试矩阵辅助

`Test matrix helper` 会生成一份上下文报告，帮助你在游戏内确认当前场景是否适合覆盖测试项。报告包含：

- 当前 actor、cell、zone、profile、安全扫描和存档痕迹审计摘要。
- 当前 zone / 背包中是否检测到商人、液体容器/液体电池、枪械、弹药、电池、data disk、书籍、tinker bits、modded-item-like 物品和储物容器。
- Joppa、Grit Gate、商人、液体、枪械、弹药、data disk、书籍、modded item、卸载前 footprint 的覆盖提示。
- 主要功能开关状态，以及下一步建议动作。

这个命令不会记录测试通过/失败，也不会写存档；它只把当前上下文写入弹窗和日志。真正通过仍以 `Docs/TestPlan.zh-CN.md` 的动作和你的实际观察为准。

弹窗后可以选择 `Run final validation wizard`，它会按剩余非暂缓 milestone 逐项显示验收条件，并让你把实际观察到的 pass/fail/blocked/needs retest 批量写入外部 `Config/state/test_matrix.json`。选择 `pass` 前必须已经完成对应游戏内动作；它不会自动判断测试成功。

也可以选择 `Record a manual test result`，把你刚刚观察到的单条 pass/fail/blocked/needs retest/note 写入同一个外部 JSON。记录包含测试项、结果、备注、当前 zone、profile 和本地时间。也可以从同一个菜单查看或清空记录。

`Show milestone readiness` 会读取 `test_matrix.json`，汇总剩余非暂缓 milestone 是否已有最新 `pass` 记录。它只做证据汇总，不会自动修改 milestone。

`Export validation markdown` 会把当前 `test_matrix.json` 记录导出到 `Logs/InGameValidationResults.md`。报告列出剩余非暂缓 milestone、矩阵子项、缺失 pass 证据和所有手动记录，方便测试后审查并手动更新 `Docs/Milestones.zh-CN.md`。

`Apply milestone checklist from pass records` 会在你确认后读取最新 pass 证据，并只回填三条非暂缓实测 milestone：卸载不崩溃、Trade UI vendor junk、完整 in-game test matrix。写入前会备份到 `Logs/Milestones.zh-CN.before-test-update.md`；Milestone 9 自动战斗保持暂缓，不会被这个命令修改。没有最新 pass 证据时它会拒绝写入。

这些记录不进入 Caves of Qud 存档；它们只是我们调试和验收 milestone 的外部证据。是否把 milestone 的进游戏项打勾，仍以你实际跑完对应动作并确认结果为准。

## macOS Harmony 启动问题

Apple Silicon 原生启动时，如果 `Player.log` 出现 `mprotect returned EACCES`，Harmony patch 可能不会生效，所有依赖 Harmony 的 QoL mod 都可能受影响。测试本 mod 时请优先让 Caves of Qud 以 Rosetta/x86_64 运行，并检查日志里没有 `MODERROR [Qud Autopilot]`。

无图形 batch 启动只用于检查 mod 加载和 patch 安装；它不会显示游戏窗口，也不能替代实际进游戏测试。

## Trade UI 出售诊断

`QudAutopilot_RunSell` 在 Trade UI 中只选择待售候选，不确认交易。执行报告会写入日志，包含 trader、TradeScreen 类型、交易列表 sides/entries、执行前后 selected total、使用的选择后端，以及是否调用了 TradeScreen totals/view refresh。

测试 Trade UI 时，先运行 `Preview vendor junk` 确认候选，再进入原版 Trade UI 运行 `Run vendor junk in trade UI`。如果日志里 `Selected in trade UI` 等于候选数，`TradeScreen refresh attempts` 大于 0，且界面 totals 与选择状态一致，就可以在 `Test matrix helper` 里记录 `Trade UI vendor junk selection = pass`。

## Blueprint / 物品信息面板

`Blueprint / local XML panel` 会显示对象基础信息、运行时 parts、blueprint 继承链、tags/properties/stats、XML 摘要，以及增强物品信息。增强段会聚合常见武器、弹匣、电池和可使用物品字段，例如 PV/damage/range、弹匣容量、ammo type、当前弹药、电池/charge、charge percentage 和 use 次数。

`Local wiki/XML item action` 默认开启。开启后，对象的原版 item action / context menu 会出现 `open local wiki/XML panel`，直接对当前选中对象打开同一个本地面板。这个入口只读取本地 game object / blueprint / XML 数据，不访问网络 wiki。

这个面板只读对象和 blueprint 数据，不修改物品，也不向存档写入自定义状态。

## 区域战利品浏览器

`Browse/sort zone loot` 会复用区域拾取的候选过滤和 `autoget.json` allow/deny 规则，然后只在运行时把候选列表排序展示：

- 距离：最近优先。
- 价值：基础价值最高优先。
- 价值/重量：高价值轻物优先。
- 重量：最重优先。
- Tinker bits：有 bits 且材料更丰富的物品优先。
- 名称：A-Z。

浏览器可只显示报告，也可以启动运行时 AutoAct 去拾取选中的单个物品或全部排序候选。它不给地上物品添加 beacon part，也不写入自定义存档对象。

## 结构化 Preview 浏览器

`Structured preview browser` 是只读候选浏览器。它可以从以下来源生成列表：

- 背包/装备直接物品。
- `disassemble.json` 命中的拆解候选。
- `sell.json` 命中的待售候选。
- 库存建议器的推荐、最重物品、最低基础价值/重量列表。

进入后可以输入文本过滤；过滤范围包括物品名、blueprint、规则 id、动作、bits 和原因。随后可按来源/动作、名称、重量、基础价值、基础价值/重量、tinker bits 或动作/规则排序。选中条目后会显示详情，也可以在 blueprint/XML 模块开启时跳到本地 XML 面板。

这个浏览器不会执行拆解、出售、丢弃、堆叠或拾取。若底层模块被关闭，例如拆解模块或出售模块关闭，对应来源也会拒绝浏览，避免绕过 Options 开关。

## Tidy Pack

`Run Tidy Pack once` 会先集中纯液体，再执行保守 Safe Stack。它跳过液体容器、普通容器、未识别 artifact、data disk、有 cell 的物品和其他容易带状态差异的对象，避免出现 M32's QoL 评论区提到的液体容器堆叠副作用。

`Auto tidy after Qud Autopilot pickup` 当前仍是过渡开关，不建议长期常开。实际测试表明拾取后立即整理太频繁，后续应改成更长间隔的触发策略，例如每日一次、睡眠/长休后、切区后，或只保留玩家主动执行。这个改动还没写进代码，测试时以手动 `Run Tidy Pack once` 为准。

## 自动充能/换电池

`Run charge maintenance once` 会扫描玩家直接背包和装备里的 `EnergyCellSocket` 设备，并从玩家直接背包中挑选兼容电池。默认规则为空过滤：没有启用 `charge_target` 规则时，所有安全 socket 设备都可作为目标；没有启用 `charge_cell` 规则时，所有兼容且有电量的背包电池都可作为候选。

`Run empty/missing cell replacement once` 只处理缺失电池或电量为 0 的 socket 设备；`Run charge maintenance once` 只处理缺失电池、0% 电池或临界低电量电池。当前临界阈值固定为 `<=1%`，不再提供玩家可调阈值。候选电池按电量百分比降序排序，因此会优先换上电量最高的兼容电池。

`Auto charge maintenance` 开启后，会在玩家回合开始时执行低电量维护；`Reactive cell replacement` 开启且 `Auto charge maintenance` 关闭时，只处理空/缺失电池。安全模式开启时，附近危险会阻止自动执行。只有实际换了电池才会写详细日志。

执行时只用 vanilla `EnergyCellSocket` 和玩家库存操作：旧电池回到玩家背包，新电池插入目标设备。它不会翻容器、同伴或商人库存，也不会写任何 Qud Autopilot 自定义状态到物品。

## 原版 autoget

`Apply Qud Autopilot rules to vanilla autoget` 默认开启。开启后，`autoget.json` 中 enabled 且 `action=pickup` 的规则会影响原版 `ShouldAutoget` / `CanAutoget`。显式 allow 规则可以覆盖原版 `NoAutoget` 物品，但仍会跳过 owned、important、玩家刚丢弃、容器内、生物、stasis 和 temporary 物品。

铜线自动拾取由两个选项控制：

- `Auto-pickup copper wire`：`Never`、`With Quest`、`Always`。
- `Minimum copper wire length`：最短 wire length。

`With Quest` 会参考 Argyve 的 `Weirdwire Conduit.. Eureka!` 任务阶段。

## Scrap 归一

`Normalize scrap toggle keys` 默认开启。开启后，原版 treat-as-scrap 的 key 会做两种归一：

- robot limb 使用统一 key。
- modded item 去掉 item mod profile 后缀。

这个 patch 不给物品添加自定义 part；如果玩家使用原版 scrap toggle，游戏仍会写原版 scrap toggle 状态。

## Importance Markers

`Information / wiki / Importance Markers` 菜单里没有总开关，只有各个 marker 子开关。它们只在显示名事件里临时添加 UI 标记，不保存到物品，也不改名。

具体 UI 样式：

- 未读书：名字前加绿色 adjective `[unread]`。
- 未学习 data disk：名字前加绿色 adjective `[unlearned]`。
- 低电量 energy cell：名字后加红色 tag `[low N%]`，例如 `[low 12%]`。
- 重要 NPC：名字前加黄色 adjective `[important]`。
- 传奇 NPC：名字前加品红色 adjective `[legendary]`，只使用实际 `Role=Hero` 信号，不再读取普通蓝图上的 `Hero*` 模板参数。
- 可水仪式 NPC：名字前加青色 adjective `[ritual]`。
- 商人：名字前加黄色 adjective `[merchant]`。
- 任务对象/NPC：名字前加绿色 adjective `[quest]`。
- 明确训练者：名字前加蓝色 adjective `[trainer]`；只在对象有稳定 trainer/teach tag/property 时显示。
- 会补货商人：名字前加白色 adjective `[restocks]`。

这些 NPC 标记只读原版 tag/part/blueprint，不给 NPC 添加 Qud Autopilot 的自定义 part、effect、property 或 journal note。

## 重要目标 Journal Note

`Record important target journal notes` 默认关闭。打开后，显示名事件观察到的传奇/水仪式 NPC 和商人会写入原版 journal map note；这会改变当前存档里的 journal 内容。

也可以通过统一菜单的 `Manage important target notes` 手动预览当前 zone 中可见的重要目标，或一次性为可见目标写入 note。去重索引保存在外部 `Config/state/important_targets.json`。

卸载前如果启用过此模块，先进入 `Manage important target notes`，执行 `Clear Qud Autopilot important-target journal notes`。这会删除带 Qud Autopilot secret id 或 `Qud Autopilot:` 文本前缀的原版 map note，并清空外部索引。

## 自动位置 Journal Note

`Record current location journal note` 默认关闭。打开后，进入新区时会维护一条原版 journal map note：`Qud Autopilot: Your current location`。这会改变当前存档里的 journal 内容，因此默认不启用。

统一菜单中的 `Manage current-location note` 可以手动预览将写入的 note、只更新一次当前地点 note，或执行 `Clear Qud Autopilot current-location journal notes`。清理只删除带 Qud Autopilot secret id 或 `Qud Autopilot: Your current location` 前缀的 note。

`Add parasang region to location note` 默认开启，但只有位置 note 启用或手动更新时才会写入 note 文本。区域标记采用 3x3 parasang 代码：`NW/N/NE/W/C/E/SW/S/SE`。区域战利品浏览器的报告头部也会显示当前区域代码；这部分只是运行时报告，不写存档。

## 批量 Psychometry

`Mass psychometry prompt` 开启后，玩家主动激活原版 Psychometry 能力时，会弹出确认框询问是否对背包中所有有效已识别 artifact 执行批量 Psychometry。它不添加 Qud Autopilot 自定义 part/effect/property，但会像原版 Psychometry 一样改变角色已学配方/blueprint 知识，因此属于正常游戏存档状态变更。

## 推荐流程

1. 绑定 `QudAutopilot_OpenMenu`。
2. 运行 `Initialize/check config`，确保默认 JSON 存在。
3. 运行 `Select rule profile`，选择当前角色需要的规则 profile。
4. 运行 `Show config/log paths`，定位配置和日志。
5. 先用 preview 命令确认候选列表，再运行执行命令。
6. 调整规则后查看 `Logs/QudAutopilot.log`，确认命中和跳过原因。
7. 卸载前运行 `Prepare uninstall`。
