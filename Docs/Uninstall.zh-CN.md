# Qud Autopilot 卸载说明

更新日期：2026-07-12

Qud Autopilot 的默认设计目标是尽量不向存档写入自定义对象、part、effect 或 game system。当前默认模块使用 Harmony patch、少量全局 Options、运行时状态和外部 JSON/log 文件。

## 卸载前检查

在游戏里运行：

- `QudAutopilot_PrepareUninstall`

它会执行：

- 清理 loaded scope 内旧 Local Wiki inventory-action bookkeeping 属性。
- 扫描玩家对象、背包/装备、当前区域对象和 game systems。
- 检查是否存在类型名、属性名或属性值包含 `QudAutopilot` 的存档痕迹。
- 把完整结果写入 `Local/QudAutopilot/logs/QudAutopilot.log`。
- 在弹窗里给出是否建议继续卸载。

如果结果显示 `No QudAutopilot save-state footprint found`，说明扫描范围内没有发现我们的持久化痕迹。

2026-07-10 本地验证结果：禁用/删除 mod 后，主存档读取和保存未崩溃，当前主存档 `ModsEnabled` 为空。旧 checkpoint 可能仍记录历史启用 mod，这不等于当前主存档卸载失败。

## 推荐卸载步骤

1. 在非战斗、非自动行动中断状态保存游戏。
2. 运行 `Prepare uninstall`。
3. 如果审计没有发现痕迹，**再次保存游戏**，让本次 legacy 属性/note 清理进入存档。
4. 退出到桌面。
5. 删除或禁用 `QudAutopilot` mod 文件夹。
6. 重新启动游戏并读取存档。
7. 如果游戏提示缺失 mod 或日志中有可恢复读取错误，先查看是否仍能正常进入存档和行动。

## 配置和日志

这些文件不在游戏存档里，可以按需要保留或删除：

- `Local/QudAutopilot/rules/*.json`
- `Local/QudAutopilot/state/*.json`
- `Local/QudAutopilot/validation/`
- `Local/QudAutopilot/logs/`
- `Local/QudAutopilot/backups/` 与 `migration/`（包括只读保留的 v1 证据和当前 v2 逐文件迁移证据）

保留配置文件不会影响游戏读取存档；它们只在 mod 存在并运行时被读取。

`Local` 由 `DataManager.LocalPath("QudAutopilot")` 解析。删除 mod 文件夹不会自动删除这些本地文件；若不再需要规则、日志和迁移备份，可在完成卸载读档测试后手动删除整个 `Local/QudAutopilot`。按 `state/<GameID>/` 隔离的记录仍只是外部 JSON，不是存档内自定义类型。

逐文件迁移的 report、completion marker、approval 和精确 backup 都是存档外证据。Completion marker 只用于诊断，不是存档依赖；旧 v1 证据与当前 v2 namespace 不会在卸载后被游戏读取。为了保留故障恢复和审计机会，建议完成卸载读档矩阵前不要单独删除其中一代报告或备份。

Git 仓库只跟踪不含个人启用条目的物品规则模板、文档化的 liquids 手动默认值、位置说明和文档；运行状态与退役的 `combat.json` 不再进入发布内容。

## 可选持久化模块

两类 journal note 自动 toggle 都默认关闭。启用后，important-target observation 与 current-location update 只写带 Qud Autopilot secret ID/text prefix 的原版 map note；不写自定义 object、part、effect、ability 或 game system。Important-target 外部 index 是 best-effort：损坏时保留原字节，journal prefix cleanup 仍可独立删除已创建 note。

Batch 4/4B 的 Charge、Unload、Safe Stack 和液体整理产生的是正常原版 inventory/liquid 状态，这些结果可以随存档保存；它们不会增加 Qud Autopilot 自定义 object、part、effect、ability 或 game system 依赖。

Batch 4B-2 已删除液体字段级 rollback/process-lock，改为原版风险等价的 `possible-partial` 报告与首错停批。存档中只保留已经发生的原版形态物品/液体结果；预览、报告、停止原因和 partial 标志不写入存档。

Batch 4A 的空交易入口过滤只在运行时收紧 UI/能力判断，卸载后立即消失。批量维修/充能也不添加 Qud Autopilot object、part、effect、ability 或 game system；它沿原版相同的资格、价格、支付、维修事件、充能和堆叠链逐项提交，所以卸载后只会留下已经发生的原版形态水量、维修、充能和堆叠结果。若原版链或其他 mod 在中途抛错，也可能保留运行报告已明确标出的半提交状态；卸载不会回滚它。预览、批次进度、停止原因、possible-partial 标志和 UI 动作不会写入存档。隐藏对象、自然身体对象、已植入义体和稀有液体不由该批次处理。

Batch 6 Local Wiki/Structured Preview 只读当前对象与本地 XML，共享的未鉴定 disclosure gate 不向对象写 Qud Autopilot 属性。新 inventory handler 在原版 handler 前消费自定义 command，不再新建旧 inventory-action bookkeeping；`Prepare uninstall` 仍会清理 loaded scope 内旧版已留下的属性。Spoiler toggle、面板快照、搜索文本和 `[SPOILER]` 标记都是外部设置/运行时状态，不是存档自定义类型。

Mass Psychometry 也不添加 Qud Autopilot object、part、effect、ability 或 game system。它会像原版 Psychometry 一样写入角色的原版 learned blueprint / known recipe 状态；这些已学配方在卸载 mod 后不会被撤销，也不需要 Qud Autopilot 类型才能读取。Batch 6 只有隔离/源码边界证据；真实 recipe 存档、禁用/物理移除 mod 后读档仍必须纳入卸载矩阵。

Batch 7 的 Watervine/blocked-path 过滤只改变运行时是否向原版 message queue 发出某条文本，不写物品/NPC/zone/存档属性。Blocked-path 的上一条 GameID/zone/text/turn 与 player/blocker 对象弱引用只存在于当前进程，不序列化；关闭总开关/子开关会清窗口，移除 mod 后 patch 与缓存一起消失。Watervine 判定只读 blueprint、runtime `SeenMessage`、原版 importance 和 `Brain`，不修改它们。

Batch 3 hotfix 的单一 item-event hook 只在当前 autoexplore 事件返回边界调整进程内 `Command`/`AllowRetry` 字段，不向 actor、物品、zone 或存档添加属性/类型。退出进程或移除 mod 后没有 pending、token 或自定义状态需要清理。

Batch 8 的 zone/rest Tidy scheduler 只把上一 playable ZoneID、rest 会话与 pending reason 保存在当前进程的静态内存中，并按 live game 引用 + vanilla GameID 切换清空。它不添加 Qud Autopilot object、part、effect、ability、property、game system 或外部 pending/cooldown 文件；物理移除 mod 或退出进程后，未消费事件直接消失。默认关闭的自动 toggle 位于存档外 `automation_settings.json`，保留它不会让没有 mod 的存档依赖自定义类型。已经执行的 Tidy 只留下 Batch 4B 原版形态液体/堆叠结果，其卸载语义与手动 Tidy 相同。Busy AutoAct、非 playable 上下文或 safety/settings 拒绝会消费并跳过，不会在禁用/重新启用 mod 后补跑。

Batch 8 当前有 59/59 隔离/源码边界、全 Scripts 编译、旧 harness 回归及一次 zone-triggered Tidy smoke 证据；禁用 toggle、禁用 mod、物理移除 mod、保存/重载与回访旧 zone 的真实卸载矩阵仍 `not verified`。

Batch 8A Auto-dig assistance 只在第一次玩家手动 bump 时调用原版 `AutoEquip`，不会向任何对象添加 Qud Autopilot part/effect/ability/property/token，也不 patch `PathAsBurrower`。成功后存档可以像普通手动装备一样留下原版装备关系；digging tool 的原版 `EquippedEvent` 也可能按本体规则让玩家持有原版 `Digging` part/ability。这不是 Qud Autopilot 自定义类型，移除 mod 后装备和原版挖掘仍可读取；本 mod 不自动换回或清除它，玩家可在卸载前按正常 UI 自行换回武器。

Auto-dig 的 call-site 判断和“bump again”提示没有持久状态：当前实现只在 `XRLCore.PlayerTurn` 调用栈中决定是否委托 `AutoEquip`，结束后没有 pending、scheduler 或 token 要清理。旧 Qud Autopilot 开发方案曾直接添加/移除 `Digging`，该路径从当前生产源码不可达；历史 Qud Autopilot 存档仍要在三类迁移矩阵中检查异常 Dig ability，不能用新实现的无自定义类型边界推断旧痕迹不存在。Workshop `3602041641` 的自定义 command-listener 属于该 Workshop，不由 Qud Autopilot 清理。Batch 8A 只有 53/53 隔离/IL/源码边界与全 Scripts 编译证据；真实装备后保存/重载、禁用/物理移除、换回武器、旧存档和 Workshop 共存均 `not verified`。

外部 log dedup 只写 `Local/QudAutopilot/logs/QudAutopilot.log` 与可选 `Player.log` mirror，这些不是存档数据。禁用/卸载 mod 不会删除外部日志；如不再需要，可在完成读档回归后按上文手动删除 Local 目录。Batch 7 只有 56/56 隔离/源码边界与全 Scripts 编译证据；真实禁用/物理移除、Workshop 共存和长时运行仍未验证。

如果你手动打开过 `Record important target journal notes`，它会写原版 map note。卸载前建议：

1. 进入 `QudAutopilot_OpenMenu`。
2. 选择 `Manage important target notes`。
3. 先把 `Automatic journal notes` 切为 `OFF`。
4. 再选择 `Clear Qud Autopilot important-target journal notes`。
5. 运行 `Prepare uninstall`。

如果你手动打开过 `Record current location journal note`，或使用过 `Manage current-location note` 的一次性更新，它也会写原版 map note。卸载前建议：

1. 进入 `QudAutopilot_OpenMenu`。
2. 选择 `Manage current-location note`。
3. 先把 `Automatic current-location note` 切为 `OFF`。
4. 再选择 `Clear Qud Autopilot current-location journal notes`。
5. 运行 `Prepare uninstall`。

必须先关自动 toggle 再清理：否则下一 player turn 或换区可能按仍启用的设置重新创建 note。若 important-target 外部 index 损坏，cleanup 会保留该外部 JSON 原字节并明确报告；这不阻止它按 journal prefix 删除当前存档里的 Qud Autopilot note。

## 如果审计发现痕迹

不要直接删除 mod。先保留当前存档和日志，检查 `QudAutopilot.log` 中的 `Full audit` 段落，确认痕迹来自：

- 旧开发存档里的遗留 command listener part。
- 后续可选模块写入的 journal note 或原版状态。
- 其他测试代码添加的 `QudAutopilot` 属性。

当前代码保留了旧开发 listener 的清理壳，读档后应自动自删；Local Wiki 旧属性也会在 `Prepare uninstall` 的 loaded scope 内清理。如果仍有残留，需要先进入游戏、保存，再重新运行 `Prepare uninstall`。未加载区域仍不在有限扫描/清理范围内，最终结论必须以三类卸载存档矩阵为准。
