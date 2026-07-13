# Qud Autopilot 验证证据档案

更新日期：2026-07-13

本文件是构建、静态断言和受控实机结果的唯一长期摘要。活跃待测项见 `TestPlan.zh-CN.md`；不可变审计起点见 `ValidationBaseline.zh-CN.md`。

## 1. 当前环境

- 当前游戏测试分支：`main`
- 当前证据 commit：`5192084 fix: avoid by-ref autoexplore harmony wrapper`
- 游戏程序集：`Assembly-CSharp, Version=2.0.211.50`
- 程序集 SHA-256：`e1b44f36566b03811d138c30e8e20175b6463e2f6f8c2be30069688ed8dd651d`
- Unity：`6000.0.77f1`
- 设计/回滚历史分支：`audit/safety-refactor-plan`、`refactor/safety-hardening`

## 2. 66-script 真实运行证据

会话开始：2026-07-12 22:10:42 AEST。

`build_log.txt`：

- Qud Autopilot 只加载 `Scripts` 与 `XML`；
- `Compiling 66 files...`；
- compile `Success :)`；
- Harmony `Success :)`；
- `MOD_LYM_QUDAUTOPILOT` 已定义；
- 最终加载顺序为 QudAutopilot #1、QudTweaker #2。

`Player.log`：

- Qud Autopilot 位于 enabled mods；
- game-loaded session、配置检查与 bootstrap 成功；
- Commands root 为 1 base + 2 mod files，不再出现 `Unexpected EndElement for keyboardBind`；
- 22:15:51 加载 5 条 autoget allow / 0 条 deny 规则。当前生产源码中，该路径只能由新的 `AutopilotAutoexploreItemEventPatch` 进入，因此证明 item-event hook 至少真实命中一次；
- 从该 hook 命中到约 22:37:37 成功保存，继续运行约 21 分 46 秒。

当前 session 精确故障计数：

| 指纹 | 次数 |
|---|---:|
| `CheckForAdjacent_Patch` | 0 |
| `GetTypeInfoCount` | 0 |
| `PlatformNotSupportedException` | 0 |
| `RunSegment` | 0 |
| `MODERROR` | 0 |
| Qud Autopilot `[Warn]` / `[Error]` | 0 |

结论：loader、compile、Harmony、Commands XML 和新 hook runtime smoke 为 pass。日志不能单独证明普通、adjacent、`AutogetOnly/GetAdjacentAction` 三入口分别覆盖或完整 100-turn 行为，因此 Autoexplore 仍在活跃矩阵。

启动阶段两个 Galaxy SDK exception 块、Steam no-appID、QudTweaker 概率归一警告、原版 `Bit '0'` 和 Unity RectTransform 文本均不来自 Qud Autopilot。

## 3. 当前运行观察

### Tidy

- 18 次不同 playable ZoneID 的 zone change 正常运行；
- 1 次 `r` 休息在至少一个玩家回合后完成/手动取消并运行；
- 1 次 zone change 因扫描范围内 croc 被安全跳过且不重试；
- 没有 pickup 后误触发证据。

这证明主要调度链真实可达，但不覆盖 `r+`、`z`、所有威胁/伤害/开关/busy AutoAct 和卸载组合。

### Auto Charge

- 3 次 replacement 通过原版事务提交；
- 每次最多一个原版 replacement action；
- `Possible partial result: False`；
- 日志显示默认空规则策略使用过 biodynamic、solar、antimatter cell。事务成功不等于价值选择已被产品确认。

### 日志热路径

约 26 分钟内，日志 dedup 压缩了 3295 条重复的空 `charge.json` rule-load 消息。配置 repository 避免了重复发布有效 snapshot，但调用链仍会物化规则并进入日志层。这是已确认的性能/维护性候选，不是本次功能错误。

## 4. 自动验证快照

针对当前生产源码和游戏程序集：

| Harness | 结果 |
|---|---:|
| Batch 3 autoget hotfix | 30/30 |
| Batch 4B-0 | 50/50 |
| Batch 4B-1 | 66/66 |
| Batch 4B-2 Charge | 33/33 |
| Batch 4B-2 Liquid | 37/37 |
| Batch 4B-2 Safe Stack / Unload | 34/34 |
| Batch 4B-3 | 72/72 |
| Batch 5 | 50/50 |
| Batch 6 | 66/66 |
| Batch 7 | 56/56 |
| Batch 8 | 59/59 |
| Batch 8A | 53/53 |
| 合计 | **606/606** |

全部 66 个 `Scripts/*.cs` 使用当前游戏 Managed 引用、warnings-as-errors 编译 exit 0。XML、发布 JSON、manifest loading roots 和 diff check 通过。

这些结果保护源码形状、纯逻辑和隔离事务；不替代 TestPlan 中的真实对象、UI、其他 mod 和卸载矩阵。

### 2026-07-13 拆解简化 / 18-ID 液体候选

实现主提交为 `e122c36 feat: simplify disassembly and safe liquid tidy`；最终 completion-audit 修正位于同一 `codex/disassembly-liquids-refactor` 分支的后续提交，整组候选基于 `95340e0`。

- 66 个 `Scripts/*.cs` 使用 .NET SDK 7.0.401 Roslyn、当前游戏 Managed assemblies、`/nostdlib+` 与 warnings-as-errors 静态编译 exit 0；输出只写 `/tmp/QudAutopilot.Build/`。
- `git diff --check` 通过。
- `Config/rules/disassemble.json` 当前发布 SHA-256：`c169f50240624832326aacb83b51abb4c5818beed5af529c0acdce84d7fbe47a`。
- `Config/rules/liquids.json` 当前发布 SHA-256：`e3ec71a734de9c01b1c0a48cd42aff04efe91cd41c4a0795efb408d698cdf120`。
- 只读独立审计复核了原版拆解链、Sundries narrowing、一次性迁移、direct-holder 边界、18-ID 分类、共享空容器、cell role、配置指纹和菜单索引。最终完成性审计又收口了两处语义：游戏菜单不再用自由文本新增拆解 Blueprint；Preview 与 Run 对 socketed/functional/source/target role 使用相同可执行计划边界。

候选源码最终自动结果：

| Harness | 结果 |
|---|---:|
| Batch 3 autoget | 30/30 |
| Batch 4B-0 | 50/50 |
| Batch 4B-1 | 71/71 |
| Batch 4B-2 Charge | 33/33 |
| Batch 4B-2 Liquid | 52/52 |
| Batch 4B-2 Safe Stack / Unload | 34/34 |
| Batch 4B-3 | 72/72 |
| Batch 4B-3 Disassembly Migration | 19/19 |
| Batch 5 | 50/50 |
| Batch 6 | 66/66 |
| Batch 7 | 56/56 |
| Batch 8 | 59/59 |
| Batch 8A | 53/53 |
| 合计 | **645/645** |

验证期间游戏 PID 56588 始终保持旧的已加载程序集；没有重启、热加载、修改活动 Local 配置或执行 gameplay 测试。因此上述候选只能在完整退出并重启游戏后进入 TestPlan 的真实验证，不能把旧 Tidy smoke 或 Mass Psychometry 观察自动转移为新拆解/液体策略的通过证据。

## 5. 配置与迁移证据

当前语义：

- 可变数据位于 `DataManager.LocalPath("QudAutopilot")`；
- 有效 Local target 永远权威；
- 无效 Local target 原字节保留，只暂停对应文件；
- target 缺失时，known packaged/default 可逐文件初始化；
- 修改过的 legacy 文件必须先建立并校验内容寻址 backup；ambiguous 集合只可在持久审阅证据和精确 fingerprint 下批准；
- 一个文件的 backup/write/report 失败不封锁无关文件；
- completion marker 只作诊断，不是全局 gate；
- settings v1/v2→v3 先保存精确原字节备份，重验来源 SHA，再走正常 validated atomic writer；
- primary 成功后 LKG 失败只记录 warning，不能把已提交 primary 报告为未写。

保留的失败边界：

- 配置单文件仍要求原子 replace、精确 backup 和来源冲突保护；
- 游戏对象事务不伪造强于原版的 rollback；
- migration 不提供多文件全局原子性；
- v1 迁移证据与 backup 保持只读，当前证据使用 v2 namespace。

低层空 Local、marker、BOM/CRLF、损坏 JSON、backup/target/report 故障、source drift 和 approval 子集均已有隔离 harness。发布前只保留实际空 Local/升级 Local bootstrap smoke。

## 6. 当前实现边界

- Autoget 不 patch `CanAutoget`、全局 `ShouldAutoget` 或三个 Autoexplore 决策方法；只在 exact item-event return 调整事件字段。
- Nearby/Zone Pickup 使用逐回合 OngoingAction，一次 callback 最多一个原版动作。
- Disassembly、buy/sell、Zone Trade 和 vendor services 已实现，但真实矩阵仍开放。
- Charge/Unload/Safe Stack/Liquid 每项委托原版事务，失败首错停批并准确报告 possible-partial，不手写对象字段回滚。
- Local Wiki disclosure 在 action、handler、renderer 三层重验；未鉴定 spoiler 默认关闭。
- Markers 是 display-only；journal note 默认关闭并提供 prefix cleanup。
- Tidy pending、日志缓存和 marker transient state 只存在进程/外部 Local，不引入自定义存档类型。
- Auto-dig 只在第一次手动 bump 委托原版 AutoEquip；下一次 bump 完全 vanilla。

## 7. 保留的历史故障

### Loader 根目录越界

旧 manifest 默认扫描 mod 根，导致 Tools harness 和 SDK `obj` 进入游戏编译：106 个 C#、265 个错误。修复 commit `166d4c8` 把加载根限制为 `Scripts`、`XML`。失败数字只作历史回归证据。

### Autoexplore by-ref Harmony wrapper

旧 7 参数 `CheckForAdjacent` wrapper 在 macOS Mono/Rosetta 进入 `ParameterInfo.GetTypeInfoCount` unsupported path，同一会话记录 6,188 次异常并卡死。修复 commit `5192084` 删除三个方法级 patch，改为无 by-ref、无 `__result` 的 item-event hook。

旧失败日志已轮换；6,188 不能计入当前成功会话。

### 原版 Replace Cell partial

`EnergyCellSocket.AttemptReplaceCell` 可能在安装新 cell 失败后已经拆下旧 cell，却报告成功。Qud Autopilot 只按最终 socket 结算并停止，不手写恢复。可提交上游的独立报告见 `UpstreamEnergyCellReplacementBugReport.md`。

### 原版 CheckStack partial

`CheckStack()` 可能先增加目标 Count，再遇到来源销毁 veto。Qud Autopilot 检测必要守恒后停止并报告，不直接写 Count 或伪造回滚。

## 8. 仍未验证

- Autoexplore 三入口、100 turns、其他 mod veto；
- Pickup topology/energy；
- 自动拆解；
- buy/sell、Zone Trade、空交易入口和 vendor services；
- inventory veto/异常/原版 partial 的完整真实矩阵；
- Wiki/Psychometry/markers/journal/message filters/Auto-dig 的完整真实矩阵；
- 三类禁用、物理移除、重装存档。

以上项目不得被本文件中的 static pass 或 runtime smoke 自动改写为 `verified`。
