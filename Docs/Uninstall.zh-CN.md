# Qud Autopilot 卸载说明

更新日期：2026-07-11

Qud Autopilot 的默认设计目标是尽量不向存档写入自定义对象、part、effect 或 game system。当前默认模块使用 Harmony patch、少量全局 Options、运行时状态和外部 JSON/log 文件。

## 卸载前检查

在游戏里运行：

- `QudAutopilot_PrepareUninstall`

它会执行：

- 扫描玩家对象、背包/装备、当前区域对象和 game systems。
- 检查是否存在类型名、属性名或属性值包含 `QudAutopilot` 的存档痕迹。
- 把完整结果写入 `Local/QudAutopilot/logs/QudAutopilot.log`。
- 在弹窗里给出是否建议继续卸载。

如果结果显示 `No QudAutopilot save-state footprint found`，说明扫描范围内没有发现我们的持久化痕迹。

2026-07-10 本地验证结果：禁用/删除 mod 后，主存档读取和保存未崩溃，当前主存档 `ModsEnabled` 为空。旧 checkpoint 可能仍记录历史启用 mod，这不等于当前主存档卸载失败。

## 推荐卸载步骤

1. 在非战斗、非自动行动中断状态保存游戏。
2. 运行 `Prepare uninstall`。
3. 如果审计没有发现痕迹，退出到桌面。
4. 删除或禁用 `QudAutopilot` mod 文件夹。
5. 重新启动游戏并读取存档。
6. 如果游戏提示缺失 mod 或日志中有可恢复读取错误，先查看是否仍能正常进入存档和行动。

## 配置和日志

这些文件不在游戏存档里，可以按需要保留或删除：

- `Local/QudAutopilot/rules/*.json`
- `Local/QudAutopilot/state/*.json`
- `Local/QudAutopilot/validation/`
- `Local/QudAutopilot/logs/`
- `Local/QudAutopilot/backups/` 与 `migration/`

保留配置文件不会影响游戏读取存档；它们只在 mod 存在并运行时被读取。

`Local` 由 `DataManager.LocalPath("QudAutopilot")` 解析。删除 mod 文件夹不会自动删除这些本地文件；若不再需要规则、日志和迁移备份，可在完成卸载读档测试后手动删除整个 `Local/QudAutopilot`。按 `state/<GameID>/` 隔离的记录仍只是外部 JSON，不是存档内自定义类型。

Git 仓库只跟踪全部禁用的规则示例、位置说明和文档；运行状态与退役的 `combat.json` 不再进入发布内容。

## 可选持久化模块

Journal note 默认关闭。Important-target 新 note 创建在安全重构期间额外处于 `safe-paused`；既有 note 的 index 和清理入口仍保留。Current-location note 仍可按原开关写入原版 map note。

如果你手动打开过 `Record important target journal notes`，它会写原版 map note。卸载前建议：

1. 进入 `QudAutopilot_OpenMenu`。
2. 选择 `Manage important target notes`。
3. 选择 `Clear Qud Autopilot important-target journal notes`。
4. 再运行 `Prepare uninstall`。

如果你手动打开过 `Record current location journal note`，或使用过 `Manage current-location note` 的一次性更新，它也会写原版 map note。卸载前建议：

1. 进入 `QudAutopilot_OpenMenu`。
2. 选择 `Manage current-location note`。
3. 选择 `Clear Qud Autopilot current-location journal notes`。
4. 关闭 `Record current location journal note` 选项。
5. 再运行 `Prepare uninstall`。

## 如果审计发现痕迹

不要直接删除 mod。先保留当前存档和日志，检查 `QudAutopilot.log` 中的 `Full audit` 段落，确认痕迹来自：

- 旧开发存档里的遗留 command listener part。
- 后续可选模块写入的 journal note 或原版状态。
- 其他测试代码添加的 `QudAutopilot` 属性。

当前代码保留了旧开发 listener 的清理壳，读档后应自动自删；如果仍有残留，需要先进入游戏、保存，再重新运行 `Prepare uninstall`。
