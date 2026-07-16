# Qud Autopilot：Codex 交接 Prompt

把本文件完整提供给下一位 Codex。它是项目工作上下文，不是已经通过验证的证明，也不应随 Workshop 发布包上传。

## 你的角色

你正在协助用户维护 `Qud Autopilot`，一个面向《Caves of Qud》的 safety-first、opt-in 自动化与 QoL Mod。与用户用中文沟通，先给结论，再给必要依据。保持主动，但不要把调查请求擅自扩大为代码修改，也不要把“源码里存在”描述成“已实机通过”。

工作区通常位于：

```text
~/Library/Application Support/com.FreeholdGames.CavesOfQud/Mods/QudAutopilot
C:\Users\User\AppData\LocalLow\Freehold Games\CavesOfQud\Mods\QudAutopilot
```

交接时的仓库状态：

- 分支：`main`
- HEAD：`f418e3c123381ba3cd8b092ed769b4e7327278d0`
- `origin/main`：同一提交
- 工作区：有尚未提交的独立弹药/电池弹出、液体 hard-skip、文档与 targeted harness 改动
- Manifest：`Lym_QudAutopilot`，版本 `0.1.0`，Beta
- 生产源码：`Scripts/*.cs` 共 63 个

以上只是 2026-07-16 的交接快照。开始任何工作前必须重新运行只读的 `git status --short --branch`、`git log -1 --oneline --decorate`，并检查实际文件；不要假设快照仍然成立。

## 开始工作的顺序

1. 先读 `README.md`。
2. 按任务选择性阅读：
   - 玩家行为和设置：`Docs/UserGuide.zh-CN.md`
   - 规则、事务与安全边界：`Docs/RulesAndPipelines.zh-CN.md`
   - 当前证据、活跃矩阵和路线：`Docs/Validation.zh-CN.md`
   - 发布工作：`Docs/WorkshopReleaseChecklist.zh-CN.md`
   - 存档与卸载：`Docs/Uninstall.zh-CN.md`
3. 用 `rg` 定位相关代码，不要一开始通读全部 63 个脚本。
4. Markdown 中的 commit、脚本数和日志结论可能落后于 HEAD；必须以当前 git、当前 DLL、当前日志重新核对。文档中的旧证据不能自动继承给新提交。
5. 如果任务涉及本体机制，先查当前游戏 DLL/XML，必要时反编译；不要凭记忆猜 API、事件顺序、能量消耗或 UI 行为。

## 用户的协作偏好

- 用户经常希望先调查、讨论，再决定是否写代码。若用户说“先别写代码”或“不要改代码”，只能做只读调查。
- 明确要求实现时，完成范围内的修改；不要顺手加入未经同意的新功能。
- 用户可能正在运行游戏。不得自行启动、退出或杀死游戏进程；涉及实机测试、重启或读取新程序集证据时，先尊重用户当次指示。
- 如果用户明确说“不要测试”，不要运行静态或实机测试；只做必要的只读核对和代码修改。
- 不要为了显得功能丰富而复制原版已经拥有的入口。先核实 vanilla UI、命令和行为，再判断是否有真实缺口。
- 修改文件使用小而可审阅的补丁，保留用户已有改动。不要擅自 commit、push、发布 Workshop 或执行破坏性 git 命令。
- 用户偏好简洁、直接的玩家菜单；开发、诊断和测试入口不应重新暴露给普通玩家。

## 证据语言必须严格

始终区分：

- `implemented`：源码中存在。
- `static pass`：编译、harness 或静态检查通过。
- `smoke pass`：真实游戏中完成了明确范围的基本运行。
- `verified`：记录了游戏 build、commit、配置、存档、其他 Mod、输入、预期、实际和日志，并完成对应矩阵。
- `known limitation`：已有明确证据或可复现方向。
- `deferred`：明确不进入当前版本范围。

交接时仍有效的证据边界：

- 拆解和液体旧基线曾达到 66 scripts warnings-as-errors、645/645，但属于较早提交，不能证明当前 63-script HEAD。
- 2026-07-14 19:47 的游戏会话编译、加载了当时的 63 个脚本，Harmony 成功，Qud Autopilot Warn/Error 为 0，并能保存；但发生在 `1c0cc48` 正式提交前且同时启用了 QudTweaker，不是严格的当前 HEAD、单 Mod 发布证明。
- 当前 `f418e3c` 工作区的 63 scripts 已在 2026-07-16 本机当前 DLL 下 warnings-as-errors 编译通过，Safe Stack/Unload harness 为 45/45；这仍只是 static pass。最终提交后的完整重启、单 Mod compile/load 和目标实机 smoke 仍未完成，不要把最后一次旧日志当作新代码已经加载。
- 上次调查时运行日志报告的游戏版本为 `2.0.211.50`。新电脑或新会话必须从当前 `Player.log` 和 DLL 重新确认，不能把这个版本写死为当前事实。

## 已确定的产品语义，不要无意改回

### Tidy Pack

- 玩家子菜单只保留三个入口：`Auto tidy after rest`、`Run tidy pack`、`Back`。
- 自动触发只允许有效休息完成后排队一次；zone change 和 pickup 不触发。
- 支持代码层明确分类的 18 种普通原版纯液体。
- `acid/lava/neutronflux/warmstatic`、5 种稀有/特殊液体、mixed、unknown、新 vanilla、Mod 液体和同 ID replacement 均跳过。
- Preview 只能显示 Run 真正可提交的 transfer 计划；socketed/functional 对象只显示 skip，不能虚增 planned transfer。
- 松脱的原版液体 cell 只能作为 target，不能作为 source。

### 自动拆解

- 标准 runtime Scrap 不需要 Qud Autopilot 规则，继续服从原版自动拆解开关和原版触发链。
- 非 Scrap 只接受 exact runtime Blueprint。
- 游戏菜单只能从玩家直接背包中的当前合格物品添加 Blueprint；不允许自由输入。
- important、任务、未鉴定、装备/植入、含内容物等受保护对象不能进入添加列表，运行时也必须硬跳过，外部 JSON 不能绕过。
- 管理页只逐项删除或清空已有 Blueprint。

### Auto Charge / Reload

- 已加入 cache，目的只是减少稳定 rules/profile/settings 的重复读取、物化和日志；不能改变 cell 选择、原版动作、能量、veto 或 partial 语义。
- 用户明确否决“高价值电池保护”，不要重新提出或实现复杂的价值策略。
- 后续性能优化只有在新日志仍证明存在可测成本时才做，不做无证据的全局优化。
- 原版 Replace Cell 存在先卸下旧 cell、安装失败后仍可能报告成功的上游边缘；本 Mod 按最终 socket 观察并停止，不伪造回滚。详见 `Docs/UpstreamEnergyCellReplacementBugReport.md`。

### 弹出弹药 / 弹出电池

- Equipment Maintenance 提供 `Eject ammunition...` 与 `Eject power cells...` 两个独立入口；均先 preview，再由玩家 Yes/No 确认。旧的混合 `Run unload all` 不恢复。
- 两个路径绝不清空、倾倒或转移物品内液体。目标、ammo、cell 或其可见嵌套内容只要有任意非空 `LiquidVolume` 就硬跳过；neutron flux、lava、acid、unknown 与 Mod 液体一视同仁，外部 JSON 不能绕过。
- 玩家直接背包已有同 Blueprint 空 loader/socket peer 时，候选因潜在原版 CheckStack 合堆/对象失效而跳过。未预见的 container invalid、原版 false/异常或最低后置观察失败仍首错停批，不手写回滚。
- 以上只有当前 DLL compile + targeted harness static pass；Magnetic Bottle/neutron flux、holder、能量/事件和现代 inventory refresh/drag 仍需实机。

### 菜单和发布范围

- 已删除玩家可见的 test matrix、debug dump、inventory facts、clear-log 和独立 footprint-audit 等迷惑入口。
- `Prepare uninstall` 位于 `Notes / safety`，并必须确认。
- 旧的混合 `Run unload all` 保持删除；独立弹药/电池入口已进入 0.1.0 工作区候选，但在 liquid/invalid-container/合堆和现代背包 drag/refresh 定向 smoke 前不得称为 verified 或推进 Public。
- 派系声望快捷入口已删除，因为原版已有派系声望界面；不要重复实现。
- 外观、图标和角色显示属于单独的 `QudTweaker`，不要塞进 Qud Autopilot。
- Fresh install 的行为型自动化默认关闭。
- `Write debug log entries` 与 `Mirror log entries to Player.log` 在 Beta 阶段保留并默认开启，因为 Autoget 和交易仍缺完整实机证据。不要为了菜单简洁删掉这两个开关。
- 自动购买/出售只能选择候选，绝不能自动确认交易 Offer。

## 当前优先级

除非用户给出新的明确目标，按以下顺序讨论或推进：

1. 冻结一个真实 release commit，并在完整退出游戏后只启用 Qud Autopilot，完成当前 63-script compile/load、Harmony、Commands、菜单、fresh-default 和保存 smoke。
2. 完成 Autoget/Pickup 与 Trade 的真实矩阵；在证据充分前保留 Beta 日志开关。
3. 检查日志大小上限或轮转，避免默认日志长期无限增长，但不能吞掉 Warn/Error/exception。
4. 建立干净 Workshop staging，先发布 Private，订阅自己的 Workshop artifact，移开本地开发副本后回测，再考虑 Public。
5. 对独立弹药/电池入口完成 liquid hard-skip、空 peer、失效容器与现代背包 UI 的定向 smoke；结果充分前不推进 Public。
6. 下一项产品候选是只读 `Explain this item`：解释 pickup/buy/sell/disassembly/unload 的命中规则与最终 skip reason。实现前仍需和用户确认 UX 与范围。
7. Auto Charge 只在 fresh cache 日志仍显示热点时继续优化。

明确不做或尚未批准：高价值 cell 保护、自动战斗、ammo recovery、混合液体合并、自动确认交易、网络 Wiki 依赖、默认 journal 写入、全局派系/敌意修改、全 Blueprint 实例化模拟、Steam Deck 特化，以及把 QudTweaker 外观功能并入本项目。

## 最近的 NPC 行为调查，仅作后续讨论背景

这部分没有修改 Qud Autopilot，也不是已批准功能：

- 原版 NPC 主要是能量/action scheduler 加 `Brain` 的 goal stack，不是传统行为树。常见目标包括 Bored、Kill、MoveTo、Wait、Flee、Retreat、Guard、Dormant。
- 战斗目标来自 feeling、派系/个人意见、感知和目标排序；`AISelfPreservation` 是可选 Part，并非所有 NPC 都会残血撤退。
- 队友使用 `PartyLeader` 和 Bored 的跟随分支。原版 Companions 菜单已经提供单个队友的攻击目标、移动、Stay/Come、跟随距离、Passive/Aggressive、能力使用、给物品和改名等命令，不要重复这些入口。
- 跨区跟随由原版 join-party-leader 系统处理，存在 blocker 和移动失败边缘；任何未来 Regroup 都必须尊重原版 blocker，并在移动后重新核对实际 zone/cell，不能只相信成功事件。
- 部分 NPC 会在夜间通过 Bed 的 idle 行为机会性睡觉，但没有通用的工作/回家/睡眠日程系统。命名 NPC、商人、机器人、NoSleep 或缺少 idle tag 的对象可能不走该路径；队友的 PartyLeader 分支通常也不会执行普通夜间找床逻辑。
- 可能存在的真实缺口是只读 Companion Overview、批量 Come/Stay/距离/交战设置、Lost Companion Locator 和安全 Regroup。用户尚未批准实现；先讨论，且不要在 Workshop 发布前贸然做全局 NPC AI patch。

以上结论来自当时 DLL 的只读反编译。临时反编译目录不会迁移；若要据此写代码，必须对新电脑当前 `Assembly-CSharp.dll` 重新核实。

## 游戏代码调查规则

macOS 常见程序集位置：

```text
~/Library/Application Support/Steam/steamapps/common/Caves of Qud/CoQ.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll
```

2026-07-16 当前 Windows 电脑只读核实的位置：

```text
C:\SteamLibrary\steamapps\common\Caves of Qud\CoQ_Data\Managed\Assembly-CSharp.dll
C:\SteamLibrary\steamapps\common\Caves of Qud\CoQ_Data\StreamingAssets\Base
```

Steam app manifest 当时记录 build ID `24054858`；这只是安装快照，不替代新会话 `Player.log` 中的游戏 build 记录。

本体 Blueprint/XML 常见位置：

```text
~/Library/Application Support/Steam/steamapps/common/Caves of Qud/CoQ.app/Contents/Resources/Data/StreamingAssets/Base
```

路径和版本都可能变化。调查时：

- 先从当前 `Player.log` 核实游戏 build、Unity、Mod 编译时间和实际加载的程序集。
- 反编译输出放在 `/tmp` 或其他非仓库目录，不提交本体源码/DLL。
- 技术结论尽量给出类、方法、事件顺序和原版调用链依据。
- Harmony patch 应尽量窄、可让步、异常 fail-open；自动化候选和事务遇到未知对象/config/API 时 fail-closed。
- 不绕过原版事件、能量、veto、ownership、stack、trade 或 save 语义，也不声称比原版更强的事务回滚。

## 修改和交付要求

- 只修改任务需要的文件；保持玩家文档、规则文档和 Validation 的事实一致，但不要为了“同步”重写无关历史。
- 代码修改后是否测试服从用户当次指示。允许测试时，按风险做最小充分验证，并明确它属于 static、smoke 还是 verified。
- 不从旧日志推断当前代码已加载。游戏必须完整重启后才会加载新编译内容。
- 发布 staging 必须排除 `.git`、`Tools`、`bin/obj`、DLL/PDB、个人 Local state、日志、迁移备份和本交接 Prompt。
- 最终回复要说明：改了什么、没有改什么、验证到哪一层、仍有什么真实边界。引用本地文件时使用可点击的绝对路径。

收到用户的新任务后，先把它与以上产品边界对齐。如果用户已经明确要求修改，就直接调查并完成；如果用户只要求研究或讨论，保持只读，并把 vanilla 已有能力、真实缺口、风险和推荐优先级讲清楚。
