# Rules 与处理流水线

更新日期：2026-07-11

本文档说明自动拾取、拆解、购买、出售当前怎么判定。规则和状态都写在 mod 外部文件，不向游戏对象添加 Qud Autopilot 自定义持久状态。

## 外部文件

| 文件 | 用途 |
|---|---|
| `Local/QudAutopilot/rules/autoget.json` | 高级拾取/区域拾取/原版 autoget 规则，`action=pickup`。 |
| `Local/QudAutopilot/rules/disassemble.json` | 高级拆解规则，`action=disassemble`。 |
| `Local/QudAutopilot/rules/sell.json` | 高级出售规则，`action=sell`。 |
| `Local/QudAutopilot/rules/buy.json` | 高级购买规则，`action=buy`。 |
| `Local/QudAutopilot/rules/unload.json` | 卸载 ammo/cell 规则。 |
| `Local/QudAutopilot/rules/charge.json` | 充能/换 cell 规则。 |
| `Local/QudAutopilot/rules/liquids.json` | 液体整理规则。 |
| `Local/QudAutopilot/state/automation_settings.json` | 菜单里的简化规则和功能开关。 |
| `Local/QudAutopilot/state/profile.json` | 当前规则 profile。 |
| `Local/QudAutopilot/state/<GameID>/important_targets.json` | 仅属于该原版存档 ID 的外部索引。 |
| `Local/QudAutopilot/validation/test_matrix.json` | 当前永久测试矩阵的人工记录。 |

这里的 `Local` 由游戏运行时的 `DataManager.LocalPath("QudAutopilot")` 解析，不是 mod 安装目录。`Config/rules` 只保留随包发布、全部禁用的只读示例；`Config/README.zh-CN.md` 指向实际位置。

运行时配置先经过严格 schema：重复/未知字段、错误类型、越界值、重复 rule ID、未知 action、空 action 或无有效约束都会使整份相关配置 fail closed。一次 preview/run 捕获同一个 immutable snapshot；坏主文件不会自动用 LKG 或宽松默认值继续执行。LKG 只用于诊断和玩家明确恢复。

旧文件迁移顺序是 dry-run 分类 → 逐字节外部备份 → SHA-256 复核 → 精确哈希确认 → 原子写入。旧 test matrix 只进 history，旧日志只进 archive，空的全局 important-target state 不会被分配给任意 GameID，combat/protected-storage 不激活。

## 高级规则

示例：

```json
{
  "id": "low_tier_rifles_to_bits",
  "enabled": true,
  "profiles": ["tinker"],
  "action": "disassemble",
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
- `maxHighestBitTier` 用于避免拆解/处理含高阶 bit 的物品。

常用事实：

- blueprint：`item.Blueprint`
- 名字：clean display name、base display name、identified/unidentified 变体
- part：`item.HasPart(name)`
- tag/property：`item.HasTagOrProperty(name)`
- bits：`TinkerItem.Bits`
- tier：`item.GetTechTier()`
- 诊断：weight、value、parts 样本、bits、highest bit tier

## 简化规则

简化规则从菜单编辑，写到 `automation_settings.json`。它不会覆盖高级 JSON，而是追加运行时规则。

玩家可填：

- `blueprint`：精确 blueprint id。带空格的 id 用英文逗号分隔，例如 `Desert Rifle, Laser Pistol`。
- `bits`：tinker bits，支持空格或逗号，例如 `A B C`。
- `tier`：空白不限；`2` 表示最高 tier 2；`1-3` 表示 tier 1 到 3。

语义：

- 非空字段之间是 AND。
- 同一字段多个值是 OR。
- 只填 tier 很宽，不建议单独用于拾取/拆解。
- pickup 另有 `PickupLiquidContainers`。
- disassemble 的 `MaxHighestBitTier` 是全局保护，同时作用于高级规则和简化规则。

目前只有白名单。拾取的 deny 仍用 `autoget.json` 顶层 `deny`。

## 共同安全层

规则只回答“是否想处理”。真正执行前还会经过安全层：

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
| 附近拾取 | 当前格和相邻格 | `pickup` | 原版 `TakeObject`；可触发拾取后拆解。 |
| 区域拾取 | 当前 zone 地上对象 | `pickup` | 运行时 AutoAct，逐步走向目标，不加 beacon part。 |
| 原版 autoget hook | 原版 autoget 判定对象 | `pickup` | 当前仍待 Batch 3 移除 capability-veto 覆盖；完成前不能视为安全验证。 |
| 自动拆解 | 玩家直接背包 | `disassemble` | 原版 `InventoryActionEvent(..., DisassembleAll)`。 |
| 出售 | 玩家直接背包 / Trade UI 玩家侧 | `sell` | Trade UI 内设置选择数量，不自动成交。 |
| 购买 | Trade UI 商人侧 | `buy` | Trade UI 内设置选择数量，不自动成交。 |
| Zone Trade | 当前 zone 商人直接库存 | `buy`/浏览过滤 | 选择商人后打开原版 Trade UI。 |
| 液体整理 | 玩家直接背包和装备 | `liquids.json` | Preview 可用；mutation 当前 `safe-paused`，等待 P0-10 事务守恒验证。 |
| Tidy Pack | 玩家直接背包和装备 | liquids + safe stack | 液体步骤当前 `safe-paused`；保守 Safe Stack 继续执行。 |

## 关键边界

### 拾取

- 默认不拾取 owned、important、容器内物品、玩家刚丢下物、生物。
- `OverweightAllowance=0` 表示不超重；`0.1` 表示允许超过最大负重 10%。
- 液体容器默认可拾取，但仍受 owned/important/超重等过滤。

### 拆解

- 默认跳过装备、植入物、important、任务物、非空液体容器、不可拆解物。
- `MaxHighestBitTier` 用于避免拆掉含高阶 bit 的物品。
- 玩家制作/带 makers mark 的物品默认跳过。

### 交易

- 出售默认跳过装备、植入物、important、任务物、未读书、未学 data disk、非空液体容器。
- 买入/卖出都只选择候选，最终成交由玩家确认。
- `ReserveWaterDrams` 当前主要用于报告和人工确认，不自动强制成交。

### 液体/Tidy Pack

- 设计上只处理纯液体，不混合不同液体；当前 transfer 执行被临时安全封锁。
- 默认排除 neutron flux 和危险/未知混合物。
- Safe Stack 排除 data disk、未识别 artifact、液体容器、普通容器、有 cell 的物品。
- 旧拾取后自动触发将退役；目标是保留手动按钮，并用默认关闭的单一 toggle 控制真实换区/休息结束触发。

### 临时 `safe-paused`

- Charge preview 保留；旧手写 cell replacement 不可执行。
- Important-target note preview/index/cleanup 保留；新 note 创建不可执行。
- Liquid preview 与 Safe Stack 保留；`Split/MixWith` mutation 不可执行。
- enabled 规则必须有唯一非空 ID、精确已知 action 和至少一个有效 item match constraint，否则整份规则配置 fail closed 并记录文件/规则位置。

## 模拟和测试

全 blueprint 模拟入口已撤下。原因是它需要批量临时创建对象，可能触发对象初始化、part 初始化或卡顿。

安全测试方式：

- 用当前格、相邻格、当前 zone、当前 Trade UI 的真实对象 preview。
- 先 preview，再 run。
- 出现异常时查看 `Local/QudAutopilot/logs/QudAutopilot.log` 和 `Player.log`。
