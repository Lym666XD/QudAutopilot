# Qud Autopilot 测试计划

更新日期：2026-07-10

本文件只保留后续需要反复执行的测试。已经完成且稳定的细项不再逐条保留。

## 每次改动后的 Smoke Test

1. 启动游戏，确认 `Player.log` 没有 `MODERROR [Qud Autopilot]`。
2. 打开 `QudAutopilot_OpenMenu`。
3. 运行 `Show status`。
4. 运行 `Show config/log paths`。
5. 运行 `Safety report`。
6. 运行 `Audit save footprint`，预期没有 Qud Autopilot 自定义 part/effect/system/object。
7. 运行 `Prepare uninstall`，确认弹窗和日志正常。

## 当前优先测试

### 1. 规则 UI 和 Preview

目标：确认 preview 和执行同源。

测试：

- Pickup 简化 whitelist：blueprint、bits、tier。
- Disassembly 简化 whitelist：blueprint、bits、tier、`MaxHighestBitTier`。
- Buy/Sell 简化 whitelist：blueprint、bits、tier。
- 关闭对应模块后，preview/run 应 no-op 或拒绝浏览。

重点观察：

- nuclear cell 这类高阶 bit 物品不应被低阶拆解规则误拆。
- 只填 tier 的宽规则是否容易误伤。
- 日志里 skipped reason 是否足够清楚。

### 2. 自动拾取

测试材料：

- 普通允许拾取物。
- owned 物品。
- 容器内物品。
- 玩家刚丢下物。
- 液体容器。
- 接近负重上限的角色。

动作：

- `Preview nearby pickup`
- `Run nearby pickup`
- `Preview zone pickup`
- `Run zone pickup`
- `Browse/sort zone loot`

预期：

- 默认不拿 owned、容器内、important、玩家刚丢下物。
- `PickupPlayerDropped=true` 后，只有规则命中的玩家掉落物才可处理。
- `OverweightAllowance=0` 不超重；`0.1` 可到 110%。

### 3. 自动拆解

测试材料：

- 低阶 rifle。
- nuclear cell 或其他高阶 bit 物。
- 玩家制作/带 makers mark 物。
- modded item。
- robot limb。
- 装备物/重要物。

动作：

- `Preview disassembly`
- `Run disassembly`
- 开启/关闭拾取后自动拆解。

预期：

- 最高 bit tier 保护生效。
- 玩家制作物默认跳过。
- 装备/重要物不处理。
- 有敌人时安全模式阻止或中断。

### 4. Trade UI / Zone Trade

测试材料：

- 一个普通商人。
- 多个商人。
- 同伴、玩家拥有生物、非商人、玩家容器。
- 买入/卖出规则各一条。

动作：

- 进入 Trade UI。
- `Preview vendor junk`
- `Select vendor junk`
- `Preview buy candidates`
- `Select buy candidates`
- `Browse Qud Autopilot zone trade`

预期：

- 只选择候选，不自动确认交易。
- Trade totals 刷新正常。
- 退出 Trade UI 后状态正常。
- Zone Trade 排除同伴、玩家拥有对象、玩家容器、非商人。

### 5. Tidy Pack

动作：

- `Run Tidy Pack once`
- 观察液体集中、液体电池填充、Safe Stack。

预期：

- 只处理纯液体。
- 不混合液体。
- 不堆叠液体容器、普通容器、data disk、未识别 artifact、有 cell 物品。
- `Auto tidy after pickup` 当前只做回归观察，不建议长期常开。

### 6. 本地信息 / Wiki / Markers

动作：

- 从物品 action 打开 `open local wiki/XML panel`。
- 查看书、data disk、低电量 cell、商人、传奇、任务对象、trainer、restocks。
- 开关对应 marker。

预期：

- marker 只影响显示名，不写物品状态。
- 本地 XML 面板不访问网络，不修改物品。
- 关闭子开关后对应 marker 消失。

### 7. Autoexplore / Auto-dig

Autoexplore：

- 远处非追击 hostile 不应打断。
- 近处或正在追击 hostile 应打断。
- stop reason 开启时应有节流提示。

Auto-dig：

- 当前安全暂停。
- 开启后不应再获得重复 `Dig` activated ability。
- 不应因为背包里有工具就把墙直接当可通过路径。
- 真正撞墙挖掘动作完成后再补新测试。

### 8. Journal Note / 卸载

测试：

- 默认 note 功能关闭。
- 手动写一次 important target note。
- 手动写一次 current location note。
- 清理 note。
- `Prepare uninstall`。
- 禁用 mod 后读档和保存。

预期：

- note 是原版 journal 内容，默认关闭。
- 清理后 audit 不出现 Qud Autopilot 自定义 part/effect/system/object。
- 禁用/删除 mod 后主存档可读可存。

## 记录格式

```text
日期：
游戏版本：
角色/地点：
启用的其他 mod：
测试模块：
动作：
预期：
实际：
日志片段：
是否通过：
备注：
```

也可以用 `Test matrix helper` 写外部 `Config/state/test_matrix.json`，但不要把 `Config/state` 提交到 Git。
