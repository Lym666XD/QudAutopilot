# Qud Autopilot 安全重构验证基线

记录日期：2026-07-11（Australia/Brisbane）

本文件冻结 Batch 0 的审计起点，用于区分旧记录、当前未测项目和后续回归。hash 只用于迁移比对与证据定位，不表示对应行为正确。

## 代码与运行环境

- 实施起点 commit：`76dea33a96f890adc485ad7262b39878a403f10a`
- 起点提交说明：`docs: record confirmed refactor decisions`
- 分支实施起点工作树：clean
- Caves of Qud：`2.0.211.50`
- Unity：`6000.0.77f1`
- 版本证据来源：`Player.log`
- 日志 mtime：`2026-07-10 22:39:25 +1000`

以上日志来自实施前一次运行。本 Batch 没有据此宣称任何永久回归测试通过。

## 受跟踪规则文件

| 文件 | SHA-256 | 已启用规则摘要 |
|---|---|---|
| `Config/rules/autoget.json` | `580db6e9b01962ad7d248c7cc6ba2b984956fe7b73835fd0c6d0b9078371bd3f` | 5：Scrap Metal、Chem Cell、Scrap Electronics、Laser Pistol、ScrapX |
| `Config/rules/buy.json` | `abe3fd643220bfd6df53cb6cc24e2342606e384a8ccbcbb480a75984dcbdcd95` | 0 |
| `Config/rules/charge.json` | `f4dbeb190ac834b736029728f0cf7de2619982843a1ae992d875c855dcad2b7b` | 0 |
| `Config/rules/combat.json` | `d1beac602f6cc4eecff5a2047f6a11af08a4a5953cee215735cbada696c8ba9d` | 0；当前不在产品范围 |
| `Config/rules/disassemble.json` | `28e3c2693fb76cf74ef21bfb71d59b30c1a6cf7796796ed579336f852a3560d2` | 3：Scrap Metal、Desert Rifle、Scrap Electronics |
| `Config/rules/liquids.json` | `ed4b9f9a9ca9e0579a4248f9c2a50866d99df377df1c601ea31322a3a3ae2929` | 0 |
| `Config/rules/sell.json` | `b996d6bed3ef7c05dea80fb377b5171705841b207937d73c4ae313985f395b63` | 2：Steel Arrow、Lead Slug |
| `Config/rules/unload.json` | `88789851833dc62a785e40146ca96417b17945d414a658440e10d4a161b19aaf` | 0 |

注意：上述 autoget、disassemble、sell 启用项是 P0-01 的污染证据。Batch 0 只记录，不删除或改写；Batch 1 必须先备份、来源分类和确认，再净化发布模板。

## 本地状态文件

这些文件位于当前 mod 目录的 `Config/state`，受 `.gitignore` 排除，但会影响本机行为。Batch 0 不修改内容。

| 文件 | SHA-256 | 非敏感摘要 |
|---|---|---|
| `automation_settings.json` | `21df5cfa77f6cff5398c6215917a71d466b30c6559690f4a9156b00fd02d1399` | version 1；包含 Pickup/Disassemble/Trade/Equipment/Tidy/Info/Explore/NotesSafety |
| `important_targets.json` | `cb656ebf4a22c7da2de8cb9b5cb90ed7a1010215890e8acb3af82440294cec8a` | 空 records 基线 |
| `profile.json` | `67cd868f998b05db57cd68aa154ddecfe37b470348fdd278b7e233a33e2b08a3` | active profile `default` |
| `protected_storage.json` | `cb656ebf4a22c7da2de8cb9b5cb90ed7a1010215890e8acb3af82440294cec8a` | 空 records 基线 |
| `test_matrix.json` | `d6fb804e0a36145c597f14e259741a0b7bfe367ee2c2addf82e11cb6021be94b` | schema version 1；2 条旧 ID 记录 |

旧 test matrix 摘要：`save_uninstall=needs retest`、`trade_ui_vendor_junk=pass`。它们作为历史保留，但测试范围和新永久 ID 不一致，因此不能满足 `uninstall_default`、`uninstall_notes_legacy` 或其他新矩阵项目。

## 基线边界

- 没有在 Batch 0 启动游戏或执行 gameplay 测试。
- 没有移动、删除或净化用户规则/状态。
- 没有用有限 footprint audit 推导完整卸载安全。
- 后续测试必须同时记录游戏 build、mod commit、其他 mod、测试存档类型、配置 snapshot 和对象 blueprint。
- 迁移后必须保留本文件中的原始 hash，以验证备份和分类结果。

## Batch 0 静态编译证据

- 编译器：.NET SDK 8.0.127 附带 Roslyn `csc.dll`。
- 目标引用：Caves of Qud 2.0.211.50 `Managed` 目录中的 `mscorlib`、`netstandard`、`System`、`Assembly-CSharp`、Harmony、Newtonsoft.Json 和 Unity assemblies。
- 输入：`Scripts/*.cs`。
- 输出位置：`/tmp/QudAutopilot.Build/QudAutopilot.StaticBuild.dll`，不写入 mod 或存档目录。
- 结果：退出码 0，无编译错误。

这只证明当前源码能针对该游戏 API 编译；不证明 Harmony target 在运行时成功应用，也不证明任何 gameplay 回归通过。
