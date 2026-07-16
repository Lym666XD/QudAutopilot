# Qud Autopilot 卸载说明

更新日期：2026-07-14

目标：默认不让存档依赖 Qud Autopilot 自定义 object、part、effect、ability、game system 或 blueprint。运行时 patch 和外部 JSON 在禁用/移除后消失；已经发生的 vanilla 结果不会自动回滚。

## 卸载前

在非战斗、非 AutoAct 状态打开 `Notes / safety -> Prepare uninstall`，阅读确认框后选择 Yes。它是 0.1.0 唯一的卸载审计入口；没有独立 footprint-audit 或测试菜单。

它会：

- 清理 loaded scope 内旧 Local Wiki bookkeeping 属性；
- 扫描玩家、背包/装备、当前 zone 和 loaded systems；
- 查找名称/属性中含 `QudAutopilot` 的可疑 footprint；
- 把完整结果写入 `Local/QudAutopilot/logs/QudAutopilot.log`。

`No QudAutopilot save-state footprint found` 只说明已扫描范围内没有发现痕迹。Unloaded zones 不在证明范围。

2026-07-10 曾有一次禁用/删除后主存档可读可存的历史迹象，但它不是当前三类物理卸载矩阵的 verified 结果。

## 推荐步骤

1. 复制目标存档。
2. 关闭两类自动 journal note toggle。
3. 清理 important-target 和 current-location note。
4. 运行 `Prepare uninstall`。
5. 再次保存，让 legacy 属性/note 清理进入存档。
6. 完全退出游戏。
7. 在副本上禁用 QudAutopilot，启动、加载、行动、换 zone、保存、重载。
8. 再完全退出，物理移走 mod，重复上述操作并回访旧 zone。
9. 需要时重装，再次加载同一副本。

不要在唯一长期存档上首次测试物理卸载。

## 存档内可能保留什么

| 模块 | 卸载后状态 |
|---|---|
| Autoget/Pickup/Trade UI/message filters | 运行时判定消失；不留自定义类型。 |
| Charge/Unload/Repair/Recharge/Disassembly | 已发生的 vanilla 物品、cell、ammo、水量、维修、充能、bits 结果保留。 |
| Liquid/Safe Stack/Tidy | 已发生的 vanilla 液体组成、容器体积、stack 结果保留；报告/pending 不保存。 |
| Wiki/Structured Preview | 只读；旧 bookkeeping 可由 Prepare uninstall 在 loaded scope 清理。 |
| Psychometry | vanilla learned blueprint/known recipe 保留。 |
| Markers | display-only，移除后消失。 |
| Journal notes | vanilla map note 会保留，必须用 prefix cleanup 主动删除。 |
| Tidy scheduler | rest session/pending 只在进程内；退出即消失。Zone change 不参与当前调度。 |
| Auto-dig | vanilla 装备关系和工具自身的原版 Digging 行为可保留；无 Qud Autopilot token/part。 |
| External logger/cache | 不在 save；Local 文件可独立保留或删除。 |

原版或其他 mod 事务形成的 partial 也可能保留。卸载不会尝试逆转它。

## Journal note 清理

### Important target

1. 打开 `Manage important target notes`。
2. 把 `Automatic journal notes` 切为 OFF。
3. 选择 `Clear Qud Autopilot important-target journal notes`。

### Current location

1. 打开 `Manage current-location note`。
2. 把 `Automatic current-location note` 切为 OFF。
3. 选择 `Clear Qud Autopilot current-location journal notes`。

必须先关 toggle 再清理，否则下一 player turn/zone change 可能按仍启用的语义重新创建。External index 损坏时保留原字节；cleanup 仍可按稳定 journal prefix 删除当前存档 note。

## 外部文件

以下不在游戏存档：

- `Local/QudAutopilot/rules/`
- `Local/QudAutopilot/state/`
- `Local/QudAutopilot/logs/`
- `Local/QudAutopilot/backups/`
- `Local/QudAutopilot/migration/`

删除 mod 文件夹不会删除 Local。建议完成禁用/物理移除/重装矩阵后，再按需要删除整个 `Local/QudAutopilot`。删除 Local 不会让存档缺少类型，但会失去规则、日志、migration backup、note index 和其他外部恢复能力。

## 旧存档风险

三类 disposable save 永久保留：

1. 默认设置；
2. 曾启用两类 vanilla journal note；
3. 含旧 `QudAutopilot_CommandListener`、旧 Local Wiki 属性或旧 Digging 风险。

旧开发 listener 的兼容壳会在加载后尝试自删；Prepare uninstall 只清 loaded scope。不要手工编辑存档删除 part/ability。若审计发现痕迹：

1. 保留存档副本和日志；
2. 检查 `Prepare uninstall` 写入日志的完整审计；
3. 在 mod 仍存在时加载相关 zone、保存；
4. 再运行 Prepare uninstall；
5. 最终以物理移除后的加载/行动/保存/重载结果判断。

首次执行完整卸载流程时，请只对存档副本操作，并保留游戏 build、启用 Mod 列表和 Qud Autopilot 日志。
