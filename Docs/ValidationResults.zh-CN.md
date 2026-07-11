# Qud Autopilot 安全重构验证结果

更新日期：2026-07-11

本文件保留可提交、非存档专属的验证摘要。它与本机 `Config/state/test_matrix.json` 分开：后者保存手动观察，本文只记录能够复核的构建、静态断言和后续受控游戏测试结果。

## 环境

- 实施分支：`refactor/safety-hardening`
- 游戏 API：Caves of Qud `2.0.211.50`
- Unity：`6000.0.77f1`
- 实施基线：`76dea33a96f890adc485ad7262b39878a403f10a`
- 详细起点 hash：`Docs/ValidationBaseline.zh-CN.md`

## Batch 0

状态：静态验证通过；没有运行 gameplay 测试。

- 使用 .NET SDK 8.0.127 Roslyn `csc.dll`，引用游戏 `Managed` 目录的 Mono/netstandard、Assembly-CSharp、Harmony、Newtonsoft.Json 和 Unity assemblies。
- 编译输入：`Scripts/*.cs`。
- 编译输出只写 `/tmp/QudAutopilot.Build`。
- 结果：退出码 0，无编译错误。
- 永久 Test Matrix：24 个 ID，大小写不敏感唯一。
- `AutopilotTestMatrix` 不再引用或写入 Milestones 路径。

## Batch 0A

状态：静态验证通过；游戏内 `safe-paused` 行为仍是 `not verified`。

对编译产物执行的反射断言：

| 断言 | 结果 |
|---|---|
| Charge execution gate 为 safe-paused | pass |
| Important-target note creation gate 为 safe-paused | pass |
| Liquid transfer gate 为 safe-paused | pass |
| `match:null` 不构成有效规则约束 | pass |
| 只含空白字符串的 match 不构成有效约束 | pass |
| 非空 blueprint constraint 有效 | pass |
| 负 tier 单独存在不构成有效约束 | pass |
| 非负 tier constraint 有效 | pass |
| 永久矩阵含 24 个 ID | pass |
| 永久矩阵 ID 唯一 | pass |

附加静态检查：

- Display marker 不再调用 `AutopilotImportantTargets.Observe`。
- `JournalAPI.AddMapNote`、charge `SetCell`、liquid `Split/MixWith` 的旧 mutation 代码仍保留供后续正式重构，但当前入口具有独立防御 gate。
- Preview 与 Safe Stack 路径未被删除。
- `git diff --check` 无空白错误。

这些结果只证明临时封锁在当前编译产物中存在，不替代 `charge_transaction`、`journal_display_reentrancy` 或 `liquid_transaction` 的正式验收。
