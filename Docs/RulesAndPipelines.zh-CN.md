# Qud Autopilot Rules 与处理流水线

更新日期：2026-07-10

本文档说明自动拾取、区域拾取、自动拆解、自动购买和自动出售当前怎么计算规则、怎么执行，以及哪些状态会写到哪里。除特别注明外，规则和状态都写在 mod 外部 JSON，不向存档对象添加 Qud Autopilot 自定义 part、effect、object 或 game system。

## 外部文件

- `Config/rules/autoget.json`：高级拾取/区域拾取/原版 autoget 规则，action=`pickup`。
- `Config/rules/disassemble.json`：高级拆解规则，action=`disassemble`。
- `Config/rules/sell.json`：高级出售规则，action=`sell`。
- `Config/rules/buy.json`：高级购买规则，action=`buy`。
- `Config/state/automation_settings.json`：菜单里的简化白名单和策略开关。
- `Config/state/profile.json`：当前规则 profile。

这些文件都在 mod 目录下，不进入 Caves of Qud 存档。

## Workshop 参考结论

- QudUX 的 Quick Pickup 会扫描可见/已探索格子并用 AutoAct 走过去拾取；它没有给地上物品添加持久化 beacon。我们沿用“运行时候选 + AutoAct”的方向。
- AutoPickDaggers 对 autoget 很保守：无 owner、真实、非 `NoAutoget`、非 `DroppedByPlayer`、非 temporary、可拾取。我们默认也保留 `DroppedByPlayer` 保护，但加了菜单开关。
- AutoLooter 更依赖原版 `ShouldAutoget` 上下文。我们比它多做 owned、important、protected storage、carry weight 等过滤。
- You Pass by.. Nothing! 通过 patch 消息路径来抑制重复低价值消息。我们没有 patch 这类游戏提示，而是在 Qud Autopilot 日志里按 blueprint+原因折叠重复 skip 样本。
- ShoppingList 更像“购物清单提醒”。我们的 buy 实现也不自动确认成交，只选择当前 Trade UI 商人侧候选，最终 offer 仍由玩家确认。
- M32 QoL 的区域交易能力更强，但会合并商人/交易上下文。我们暂时不做虚拟跨商人交易，避免物品归属和存档状态复杂化。

## 高级规则

高级规则格式示例：

```json
{
  "id": "low_tier_rifles_to_bits",
  "enabled": true,
  "profiles": ["tinker"],
  "match": {
    "blueprintEquals": ["Desert Rifle"],
    "blueprintContains": ["Rifle"],
    "blueprintFuzzy": ["desrt rifle"],
    "nameContains": ["rifle"],
    "nameFuzzy": ["rifles"],
    "textFuzzy": ["coper wire"],
    "fuzzyMaxDistance": 2,
    "partsAny": ["MissileWeapon", "TinkerItem"],
    "tagsOrPropertiesAny": ["Metal"],
    "bitsAny": ["ABC"],
    "bitsAll": ["AB"],
    "minTier": 0,
    "maxTier": 2,
    "maxHighestBitTier": 4
  },
  "action": "disassemble"
}
```

匹配语义：

- 同一个字段里的数组是 OR。
- 不同字段之间是 AND。
- 空字段不限制。
- `enabled=false` 跳过。
- `profiles` 为空表示所有 profile 生效；非空时必须包含当前 active profile。
- `action` 必须匹配调用场景。
- `maxHighestBitTier` 用于 bits 中带数字的最高位限制，例如 `8AA` 的最高 bit tier 是 8。

当前 item facts：

- blueprint：`item.Blueprint`
- 名字：clean display name、base display name、identified/unidentified display name 变体组成的搜索文本
- part：`item.HasPart(name)`
- tag/property：`item.HasTagOrProperty(name)`
- bits：`TinkerItem.Bits`
- tier：`item.GetTechTier()`
- 诊断字段：weight、value、parts 样本、bits、tier、highest bit tier

## 简化白名单

菜单里的简化白名单写在 `automation_settings.json`。它不会替换高级 JSON，而是在加载高级规则后追加运行时规则。

玩家可编辑字段：

- `blueprint`：精确 blueprint id。带空格的 blueprint 推荐用英文逗号分隔，例如 `Desert Rifle, Laser Pistol`。
- `bits`：tinker bits，支持空格或逗号，例如 `A B C` 或 `ABC`。
- `tier`：空白表示不限；`2` 表示最高 tier 2；`1-3` 表示 tier 1 到 3。

当前只做白名单，不做简化黑名单。高级 `autoget.json` 仍支持顶层 `deny`。

简化规则语义：

- 非空字段之间是 AND。例如同时填 bits 和 tier，物品必须同时满足 bits 和 tier。
- 同一字段里的多个值是 OR。例如 bits 填 `A B C`，命中任意一个 bit 即可。
- 只填 tier 仍然会很宽，不建议在 pickup/disassemble 中单独使用。
- pickup 另有默认开启的 `simple_pickup_liquid_containers`，它与普通简化白名单分开。
- disassemble 的 `MaxHighestBitTier` 是全局拆解保护，同时作用于高级 JSON 规则和简化规则。

## 共同流水线

规则只回答“这个物品是否想处理”。每个模块还会经过自己的安全层。

共同顺序：

1. 检查菜单/外部 `automation_settings.json` 中的功能开关；全局安全/日志开关仍在 Options。
2. 执行动作前检查安全模式；preview 通常允许继续。
3. 读取当前 profile。
4. 读取高级 JSON 规则。
5. 追加 `automation_settings.json` 里的简化白名单规则。
6. 枚举候选物品。
7. 基础安全过滤。
8. deny rules 优先，当前主要用于 pickup。
9. allow rules 匹配。
10. 执行前二次确认对象仍有效。
11. 只执行选择/拾取/拆解等单步行为，不自动确认最终交易。
12. 输出摘要日志；重复 skip 样本按 blueprint+原因折叠计数。

## 自动拾取：附近拾取

文件：`autoget.json` + `automation_settings.json`

action：`pickup`

扫描范围：玩家当前格和相邻格。

基础过滤：

- actor 自身、null、invalid 跳过。
- 不在地图上跳过。
- 在 inventory/container 内跳过。
- 非真实物、不可拾取物跳过。
- important、owned、creature、stasis、temporary 跳过。
- 玩家刚丢下的物品默认跳过；`PickupPlayerDropped=true` 时允许规则处理。
- 受保护 storage cell 跳过。
- deny rule 命中跳过。
- 超过负重策略跳过。

执行：

- preview 只列候选和跳过原因。
- run 对候选调用原版 `TakeObject`。
- 如果开启 `Auto-disassemble after pickup`，并且当前安全，拾取后会按拆解规则尝试自动拆解。

负重策略：

- `OverweightAllowance=0`：拾取后不能超过最大负重。
- `OverweightAllowance=0.1`：允许超过最大负重 10%。
- 上限在代码里 clamp 到 2.0，避免误输入过大。

## 自动拾取：区域拾取

文件：`autoget.json` + `automation_settings.json`

action：`pickup`

扫描范围：当前 zone 的对象列表。

过滤：与附近拾取一致。

执行：

- preview 扫描当前 zone 并列候选。
- run 把候选交给运行时 AutoAct。
- AutoAct 每步重新找最近可达目标。
- 安全模式下每步检查 hostile。
- 到达同格或相邻格后再次检查目标仍可拾取。
- 不给地上物品添加 beacon part，不写自定义存档状态。

## 原版 autoget hook

文件：`autoget.json` + `automation_settings.json`

当 `Apply Qud Autopilot rules to vanilla autoget` 开启时，Qud Autopilot 会 patch 原版 autoget 判定，让高级 pickup 规则和简化 pickup 白名单影响原版自动拾取。

限制：

- 仍跳过受保护 storage cell。
- 默认跳过玩家刚丢下物；`PickupPlayerDropped=true` 时放开。
- 会检查简化拾取负重策略。
- 不执行 AutoAct，只影响原版 autoget 是否认为物品应被拾取。

## 液体和拾取规则

液体容器不单独设计复杂拾取规则。原因是地图上自然生成的液体容器通常价值较高，且玩家明确希望直接捡起。

当前处理：

- `PickupLiquidContainers=true` 时，拾取规则会追加一条 `partsAny=["LiquidVolume"]` 的简化 allow。
- owned、important、容器内、受保护 storage、玩家刚丢下、超重等拾取安全过滤仍然生效。
- 液体整理不读取 pickup/buy/sell 白名单，仍走 `liquids.json`。

液体整理当前算法：

- 扫描玩家直接背包和装备；如果开启，也扫描装备里的 socketed liquid cell。
- 只处理真实、非 important/quest、非 creature、非 sealed、纯液体或空的 `LiquidVolume` 容器。
- 默认排除 neutron flux。
- 按液体 id 分组，而不是把不同液体混合。
- 目标容器评分优先：兼容液体电池、穿戴中且减重的容器、suspensor 容器、大容量、轻容器。
- 尽量按 `reserveDrams` 保留指定液体量，例如默认保留 64 drams water。
- 执行使用原版 `LiquidVolume.MixWith`。

## 自动拆解

文件：`disassemble.json` + `automation_settings.json`

action：`disassemble`

扫描范围：玩家直接背包。

过滤：

- actor 无 inventory 阻止。
- null、invalid、非真实跳过。
- 不在玩家直接 inventory 跳过。
- 装备、植入物、important、creature 跳过。
- 任务/交易保护类属性跳过。
- 非空液体容器跳过。
- 无 `TinkerItem` 跳过。
- 原版 `TinkerItem` 拒绝拆解跳过。
- 玩家制作物品默认跳过；`DisassemblePlayerCrafted=true` 时放开。

玩家制作物品检测：

- 只做 best-effort，不写自定义 marker。
- 检查 MakersMark part/tag/property、`HeroAddMakersMark`、parts 名称中包含 `MakersMark`、以及可反射读取的 creator 字段。
- 检测不到时不会强行阻止，因此仍建议 preview 后再 run。

执行：

- preview 列候选、预计 item bits、blueprint cost、mod profile。
- run 通过原版 `InventoryActionEvent.Check(..., "DisassembleAll")` 提交拆解。
- safe mode 下每件物品提交前重新安全扫描。

## 自动出售

文件：`sell.json` + `automation_settings.json`

action：`sell`

扫描范围：玩家直接背包。

过滤：

- null、invalid、非真实跳过。
- actor 自身跳过。
- 不在玩家直接 inventory 跳过。
- 装备、植入物、important、creature 跳过。
- `NoTrade`、`WontSell`、`QuestItem` 跳过。
- 非空液体容器跳过。
- 书籍和 data disk 跳过。

执行：

- preview 列候选、总重量、基础价值。
- run 必须在原版 Trade UI 中执行。
- run 只把玩家侧匹配物品设置 selected count，不确认 offer。
- 执行报告记录 trader、TradeScreen 类型、selection total before/after、选择后端和 refresh attempts。

## 自动购买

文件：`buy.json` + `automation_settings.json`

action：`buy`

扫描范围：当前原版 Trade UI 中商人直接库存。

过滤：

- 必须存在 active Trade UI / TradeScreen。
- 必须能读到 trader 和 trade entries。
- null、invalid、非真实跳过。
- actor 自身、creature、important/quest 跳过。
- 只处理 `item.InInventory == trader` 的商人直接库存。
- 必须通过原版 `TradeUI.ValidForTrade(item, trader, actor, ...)`。
- 超过买入负重策略跳过。

执行：

- preview 列商人侧候选。
- run 只把商人侧匹配物品设置 selected count，不确认 offer。
- 同时尝试 legacy `TradeUI.SetNumberSelected` 和 modern `TradeScreen.NumberSelected` 后端，并尝试刷新 totals/view。
- `ReserveWaterDrams` 当前只写入报告，提醒玩家最终确认交易时保留水；代码暂不强制计算最终水余额。

当前未做的 buy 专属限制：

- 不判断 data disk 是否已学。
- 不按实际交易价格做上限。
- 不按已有数量 `buyToCount` 限制。
- 不自动先卖东西来凑钱。
- 不跨商人合并交易。

这些限制后续可以加到高级 `buy` 字段里，但当前版本保持“只选择，不成交”的保守实现。

## 安全测试方式

全 blueprint 模拟入口已从普通菜单移除。原因是它需要批量临时创建 blueprint 样本，可能触发对象初始化、part 初始化或卡顿；即使不写存档，也不适合作为常规测试工具。

当前安全测试方式是上下文 preview：

- pickup：`Preview nearby pickup`、`Preview zone pickup`、`Browse/sort zone loot`
- disassemble：`Preview disassembly`
- buy：打开原版 Trade UI 后运行 `Preview buy candidates in Trade UI`
- sell：`Preview vendor junk`
- cross-check：`Structured preview browser`

## 冲突处理

同一个 blueprint 可能同时命中 pickup、disassemble、sell、buy。处理按上下文分离：

- 地上物品：pickup / zone pickup / vanilla autoget。
- 玩家背包：disassemble / sell / unload / charge。
- 当前 Trade UI 商人侧：buy。
- 当前 Trade UI 玩家侧：sell。

同一上下文内：

1. 模块安全过滤优先。
2. pickup deny 优先。
3. allow rules 命中多个时，当前实现使用第一个命中规则。
4. 交易 run 只选择 Trade UI entry，不确认 offer。

## 当前建议

- 不建议改成“只忽略容器，其余全部自动拾取”；owned、important、temporary、玩家刚丢下物和受保护 storage 都需要保留安全过滤。
- 简化规则只做白名单；更复杂的黑名单、模糊名、本地化名、part/tag/property 仍放在高级 JSON。
- 自动购买先维持“选择清单”性质，等实测 Trade UI totals 和价格字段稳定后再加入价格/预算/已学 data disk 等强约束。
