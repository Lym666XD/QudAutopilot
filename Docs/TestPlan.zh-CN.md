# Qud Autopilot 测试行为文档

更新日期：2026-07-10

这份文档用于进游戏完整覆盖 Qud Autopilot 当前功能。Milestone 9 自动战斗暂缓；已删除的输入设备适配方向不纳入测试。

## 测试前准备

1. 备份存档，或使用新建角色测试。
2. 在 Options 里打开：
   - `Enable Qud Autopilot`
   - `Write debug log entries`
   - `Mirror log entries to Player.log`
   - `Show automation messages`
3. 绑定一个主入口：`QudAutopilot_OpenMenu`。
4. 可选在 Trade 层绑定 `QudAutopilot_RunSell`，用于交易界面内选择待售物；其他功能统一从主菜单进入。
5. 运行 `Show config/log paths`，确认路径弹窗正常，日志写入 `Logs/QudAutopilot.log`。
6. 运行 `Initialize/check config`，确认所有 JSON 存在且没有报错，重点确认 `buy.json` 和 `automation_settings.json` 存在。
7. 运行 `Show automation settings`，确认简化规则设置弹窗正常。
8. 运行 `Test matrix helper`，记录当前地点、背包/区域测试材料、安全状态和 footprint audit 摘要；之后每换到 Joppa、Grit Gate、商人、液体/枪械/data disk 测试场景时都可以再跑一次作为日志证据。
9. 优先在 `Test matrix helper` 后续菜单里选择 `Run final validation wizard`，按提示逐项记录剩余非暂缓实测结果；若只补单条结果，则选择 `Record a manual test result`。
10. 每条记录都会写入外部 `Config/state/test_matrix.json`，不进入存档；选择 `pass` 前必须已经完成对应游戏内动作。
11. 所需测试项都记录为最新 `pass` 后，可选择 `Apply milestone checklist from pass records`；确认它先写 `Logs/Milestones.zh-CN.before-test-update.md` 备份，只勾选三条非暂缓实测 milestone，且不修改 Milestone 9。

## macOS Apple Silicon / Harmony 启动检查

如果 `Player.log` 里出现 `mprotect returned EACCES`，这是 Apple Silicon 原生进程里旧 MonoMod/Harmony runtime detour 的限制，通常会影响所有 Harmony mod。测试 Qud Autopilot 时应让游戏以 Rosetta/x86_64 运行，再确认 `Player.log` 里没有 `MODERROR [Qud Autopilot]`。

我们已用无图形启动做过本地启动级复测：`arch -x86_64 CoQ -batchmode -nographics -quit` 下 `Qud Autopilot` 没有 `MODERROR`。这个命令不会显示游戏窗口，也不能替代存档、Trade UI 和 test matrix 的真实进游戏测试。

## 开关隔离测试

游戏 Options 只保留全局/日志/安全设置。功能级开关改在 Qud Autopilot 菜单里测试，并写入外部 `automation_settings.json`。

需要逐项覆盖的菜单开关：

- `Equipment maintenance`：`Auto reload empty weapons`、`Auto charge maintenance`、`Reactive cell replacement`、`Mass psychometry prompt`。
- `Tidy pack`：`Auto tidy after Qud Autopilot pickup`。该开关当前只做回归观察，不建议长期常开；自动触发策略后续会改成长间隔。
- `Information / wiki`：`Local wiki/XML item action`、`Unread book marker`、`Unlearned data disk marker`、`Low cell marker`、`Important NPC marker`、`Cooking ingredient hints`。
- `Explore`：`Auto digging (safe-paused)`、`Prepare before autoexplore`、`Autoexplore prep reloads`、`Autoexplore prep picks up allowlist`、`Autoexplore prep inventory hint`、`Ignore distant non-targeting hostiles`、`Show autoexplore stop reasons`。

测试方法：

1. 进入对应菜单，点一次 checkbox 行，确认 `[x]` / `[ ]` 状态改变。
2. 运行 `Show automation settings`，确认外部设置 summary 已变化。
3. 用对应实际行为验证开关生效。
4. 测完恢复默认值。

## 核心安全测试

1. `Show status`：确认显示当前 profile、安全模式、日志状态、auto-dig/autoexplore 状态。
2. `Safety report`：在无敌人处应显示安全；把可见敌人带入范围后应报告危险。
3. `Test matrix helper`：确认弹窗/日志里显示当前 zone、测试材料计数、功能开关、safety、footprint audit 摘要和已记录测试结果摘要；关闭 `Enable test matrix helper` 后应 no-op。
4. 在 `Test matrix helper` 后续菜单中运行 `Run final validation wizard`，至少跳过大多数项并记录一条 non-pass 结果，确认外部 `Config/state/test_matrix.json` 更新；再用 `Record a manual test result` 记录一条 `note only`，执行 `Show recorded results` 确认记录展示正常；执行 `Show milestone readiness`，确认未记录 pass 的 milestone 仍显示 missing；执行 `Export validation markdown`，确认 `Logs/InGameValidationResults.md` 生成；在没有最新 pass 证据时执行 `Apply milestone checklist from pass records`，应显示拒绝写入/无变化；执行 `Clear recorded results` 后确认记录清空。
5. `Audit save footprint`：正常情况下不应发现 Qud Autopilot 自定义 part/effect/object/system 残留。
6. `Prepare uninstall`：应弹出审计结果和卸载提示，不崩溃。
7. 关闭 `Enable Qud Autopilot` 后尝试被动功能：display marker、autoget hook、autoexplore patch、cooking hint 都应停止。

## 规则和 Profile

1. `Select rule profile`：依次切换 `default`、`minimal-safe`、`tinker`、`rifle-looter`、`merchant-run`。
2. 查看 `Show config/log paths`，确认 active profile 更新到外部 `Config/state/profile.json`。
3. `Create rule from item`：
   - 从背包物品创建 pickup allow。
   - 从地上物品创建 pickup deny。
   - 从物品创建 disassemble 规则。
   - 从物品创建 sell 规则。
4. 检查对应 JSON，确认只写外部文件，不写物品状态。

## 简化规则菜单和安全 Preview

1. 进入 `Pickup / zone loot`：
   - `Edit pickup simple whitelist`：输入一个已知 blueprint，例如 `Scrap Metal`。
   - `Set pickup overweight allowance`：输入 `0`，确认 summary 显示不允许超重；再输入 `0.1`，确认允许 10% 超重。
   - `Toggle pickup liquid containers`：关闭后再打开，确认 summary 改变。
   - `Toggle pickup player-dropped items`：关闭状态应为默认。
2. 运行 `Preview nearby pickup` 和 `Preview zone pickup`，只用当前格、相邻格和当前 zone 的真实对象检查规则；不要使用全 blueprint 模拟。
3. 进入 `Disassembly`：
   - `Edit disassembly simple whitelist`：输入一个可拆解 blueprint 或 bits。
   - 设置 `max highest bit tier`，例如 `4`。
   - 确认 `Toggle disassemble player-crafted items` 默认关闭。
4. 准备一个实际背包物品，例如 nuclear cell，运行 `Preview disassembly`，确认 `highest bit tier` 高于设置时出现在 skipped samples，而不是 candidates。
5. 进入 `Trade / buy / sell`：
   - 分别编辑 buy/sell 简化白名单。
   - 设置 `Buy overweight allowance` 为 `0` 和 `0.2` 各测试一次。
   - 设置 `Reserve water drams`，确认报告中显示该数字。
6. 打开真实 Trade UI 后运行 `Preview buy candidates in Trade UI`；运行 `Preview vendor junk` 检查 sell 规则。
7. 关闭对应模块开关后重复 preview：
   - pickup preview 受 `Enable nearby pickup module` / `Enable zone pickup and loot browser` 控制。
   - disassembly preview 受 `Enable disassembly module` 控制。
   - buy preview 受 `Enable trade buy module` 控制。
   - sell preview 受 `Enable vendor junk module` 控制。

## 拾取和区域拾荒

1. 在脚下或相邻格放一个允许拾取的普通物品。
2. `Preview nearby pickup`：应显示候选、跳过原因和规则命中。
3. `Run nearby pickup`：应只拾取候选。
4. 放置 owned 物、容器内物、重要物、刚丢下的物品、生物，确认 preview/run 都跳过。
5. 打开 `Pickup player-dropped items` 后，再用明确 allowlist 测试一次玩家刚丢下物品；预期只有规则命中且不超重时才会被处理。测试完恢复关闭。
6. 负重测试：把玩家背包加到接近负重上限，`OverweightAllowance=0` 时候选应被 skip；设为 `0.1` 后，低于 110% 上限的候选可被拾取。
7. 液体容器测试：`Pickup liquid containers` 打开时，地上安全液体容器应进入候选；关闭时应不再由简化液体容器规则命中。
8. `Apply Qud Autopilot rules to vanilla autoget` 开启时，走过规则允许物品应触发原版 autoget；关闭时不应由本 mod 触发。
9. 铜线测试：
   - `Auto-pickup copper wire = Never`：不自动拾取。
   - `With Quest`：只在 Argyve 铜线任务需要时拾取。
   - `Always`：满足长度阈值时拾取。
10. `Preview zone pickup` / `Run zone pickup`：在当前区域放多个候选，确认只处理可达、安全、非 owned、非容器内物品。
11. `Browse/sort zone loot`：分别测试按距离、价值、价值/重量、重量、bits、名称排序，并测试拾取单个候选和全部候选。

## 拆解

1. 在背包放低阶 rifle、scrap、modded item、robot limb、不可拆解物、装备物、重要物。
2. `Preview disassembly`：确认候选、bits 预估、跳过原因正确。
3. `Run disassembly`：确认只走原版 `DisassembleAll`，装备/植入/重要物不处理。
4. 用简化规则设置 `MaxHighestBitTier=4`，准备一个最高 bit tier 高于 4 的物品，确认 preview 跳过。
5. 准备玩家制作/带 makers mark 的物品，默认应跳过；打开 `Disassemble player-crafted items` 后再测试一次。
6. 开启 `Auto-disassemble after pickup`，让 pickup 拿到允许拆解物；无敌人时应自动拆解。
7. 在附近有可见 hostile 时执行，安全模式应阻止或中断。
8. `Normalize scrap toggle keys` 开启时，确认 robot limb 和 modded item scrap toggle 分组更干净；关闭时恢复原版表现。
9. `Structured preview browser` 选择 disassembly candidates，确认只列拆解规则命中物；关闭 disassembly module 后应拒绝浏览该来源。

## 出售和交易

1. 在 `sell.json` 或 trade/simple sell whitelist 启用一条安全 sell 规则，背包准备候选物和保护物。
2. `Preview vendor junk`：确认装备、植入物、important、任务/NoTrade/WontSell、非空液体容器、书籍、data disk 都跳过。
3. 与商人进入 Trade UI。
4. 运行 `Select Qud Autopilot vendor junk in trade`。
5. 预期：只把匹配候选加入出售清单，不自动确认交易。
6. 检查 trade totals 是否刷新，退出交易后状态正常；日志里应包含 trader、TradeScreen 类型、selection total before/after、backend selection counts 和 refresh attempts。
7. 关闭 `Enable vendor junk module` 后重复命令，应 no-op。
8. 自动购买：
   - 在 `buy.json` 或 trade/simple buy whitelist 启用一个安全 buy 规则，例如某个低价值 blueprint。
   - 与商人进入 Trade UI。
   - 运行 `Preview buy candidates in trade UI`，确认只列商人侧物品。
   - 运行 `Select buy candidates in trade UI`，确认只选择买入项，不自动确认交易。
   - 检查报告中的 `Reserve water drams setting`，确认它只是人工确认提示。
   - 关闭 `Enable trade buy module` 后重复 buy preview/run，应 no-op。
9. `Browse Qud Autopilot zone trade`：
   - 在同一当前 zone 内准备多个普通商人。
   - 同时准备同伴、被玩家控制/拥有的生物、奴隶/临时友军、玩家箱子、非商人生物。
   - 预期：汇总报告只列当前 zone 的有效商人直接库存，排除同伴/奴隶/玩家拥有生物/玩家容器/非商人库存。
   - 分别测试按商人、距离、价值、价值/重量、重量、物品名排序。
   - 选择一个物品，应打开该物品卖家的原版 Trade UI。
   - 选择一个商人，应打开该商人的原版 Trade UI。
   - 关闭 `Enable zone trade module` 后重复命令，应 no-op。
10. `Structured preview browser` 选择 vendor junk candidates，确认只列 sell 规则命中物；关闭 vendor junk module 后应拒绝浏览该来源。

## 信息增强、本地 XML、烹饪、Psychometry

4. 物品 action `open local wiki/XML panel`：从 inventory/context menu 打开本地面板；关闭 `Local wiki/XML item action` 后入口应消失或 no-op。
5. 烹饪提示：在 campfire cooking ingredient picker 中查看 prepared ingredient 和液体，选项行应追加 cooked meal 效果；关闭 `Cooking ingredient hints` 后恢复原版行。
6. Psychometry：在 `Equipment maintenance` 里打开 `Mass psychometry prompt`，准备已识别 artifact 和不可学习物品，主动激活原版 Psychometry 能力，应弹确认框；确认后学习可学习的原版 tinker recipe，不添加自定义 part。关闭该 prompt 后应恢复原版 Psychometry 行为。

## 重要目标和位置 Note

1. 默认 `Record important target journal notes` 和 `Record current location journal note` 应为关闭。
2. `Manage important target notes`：
   - Preview visible important targets。
   - 手动 Add journal notes once。
   - Show note index。
   - Clear notes。
3. `Manage current-location note`：
   - Preview current location note。
   - 手动 Update note once。
   - Clear notes。
4. 开启自动 journal note 后移动/观察目标，确认只写原版 journal map note。
5. 执行 cleanup 后再 Audit save footprint，确认无 Qud Autopilot 自定义 part/effect/system/object。

## 自动探索和自动挖掘

1. 携带已识别 pickaxe、jackhammer 或其他 `Drill` part 工具。
2. 开启 `Auto digging`，用方向键直接撞向普通可挖墙；当前安全版预期是不再获得原版 `Dig` activated ability，也不再把 carried tool 临时变成玩家 part。真正“按工具挖墙”的直接动作仍待后续实现。
3. autoexplore 路径上有可挖墙时，当前安全版不应再仅因背包里有工具就把墙视作可通过，避免反复撞墙；后续直接挖墙实现完成后再恢复通过测试。
4. 测试 extra-sensory hostile：
   - 远距离、未追击 hostile，autoexplore 可继续。
   - 近距离 hostile 或正在追击 hostile，autoexplore 中断。
5. `Show autoexplore stop reasons` 开启时应看到节流提示和日志；关闭后不显示提示。
6. `Prepare before autoexplore` 开启时：
   - 空枪会先 reload 并取消本次 autoexplore。
   - 相邻 allowlist 物会先 pickup。
   - 库存建议最多约 30 秒提示一次。
7. 分别关闭 prep reload / prep pickup / prep inventory hint，确认对应子行为消失。


## 记录模板

每次测试建议记录：

```text
日期：
游戏版本：
角色/地点：
启用的其他 mod：
测试模块：
相关选项：
动作：
预期：
实际：
日志片段：
是否通过：
备注：
```
