# Qud Autopilot Workshop 发布清单

更新日期：2026-07-16

目标版本：`0.1.0 Beta`

当前提交：`main / f418e3c`；另有尚未提交的独立弹药/电池弹出候选改动

## 1. 当前已有证据

- [x] 工作区干净，`main` 与 `origin/main` 一致。
- [x] 游戏于 2026-07-14 19:47 编译 63 个 production scripts 成功。
- [x] Harmony patches 应用成功。
- [x] 最新会话 Qud Autopilot `Warn=0 / Error=0`。
- [x] 最新会话多次保存成功。
- [x] 玩家菜单已删除 test matrix、debug dump、inventory facts、clear-log 和独立 footprint-audit。
- [x] `Prepare uninstall` 已移至 `Notes / safety`，并增加 Yes/No 确认。
- [x] 旧的混合 `Run unload all` 已删除；当前工作区改为两个独立确认入口，并加入不可被规则绕过的液体硬跳过。
- [x] Debug log 与 Player.log mirror 开关保留，并在 Beta 阶段默认开启。
- [x] Repair all / Recharge all commands 不再占用默认键位。
- [x] Fresh-install 行为型自动化源码默认值已改为关闭。

证据边界：19:47 的游戏编译发生在提交 `1c0cc48` 前，且该会话同时启用了 QudTweaker。2026-07-16 当前工作区的 63 scripts warnings-as-errors 与 Safe Stack/Unload 45/45 只属于静态证据；新菜单、液体跳过和合堆保护尚未加载进真实游戏。

## 2. 冻结发布候选

- [ ] 完成当前工作区改动并记录新的唯一最终 commit。
- [ ] 在最终 commit 之后完整退出并重新启动游戏。
- [ ] 只启用 Qud Autopilot，暂时关闭 QudTweaker 和其他 Mod。
- [ ] 确认 build log 中 63 scripts compile、Harmony 和 Commands 均成功。
- [ ] 加载 disposable save，行动、换区、保存、退出。
- [ ] 确认 Qud Autopilot `Warn=0 / Error=0` 且没有 `MODERROR [Qud Autopilot]`。
- [ ] 记录游戏 build、Unity 版本、commit、配置和日志时间。

## 3. 静态回归

- [ ] 使用当前游戏 DLL 对 63 个 production scripts 执行 warnings-as-errors 编译。
- [ ] 运行所有保留的 harness。
- [ ] 重新计算并记录当前断言总数；不得沿用旧版 645/645 总数。
- [ ] 检查 XML/JSON 语法。
- [ ] 运行 `git diff --check`。
- [ ] 确认没有已删除开发类、command ID 或菜单文本的残留引用。

## 4. Fresh-install 默认值

测试前备份整个 `Local/QudAutopilot`，使用空 Local 创建 disposable 环境。不要用当前个人配置证明默认值。

- [ ] vanilla autoget rule hook 默认关闭。
- [ ] liquid-container pickup 默认关闭。
- [ ] auto reload 默认关闭。
- [ ] Auto Charge 与 reactive cell replacement 默认关闭。
- [ ] Mass Psychometry prompt 默认关闭。
- [ ] Auto Tidy after rest 默认关闭。
- [ ] Auto-dig 默认关闭。
- [ ] ignore distant hostiles 默认关闭。
- [ ] Autoexplore prep 及 reload/pickup/hint 子项默认关闭。
- [ ] journal note 自动写入默认关闭。
- [ ] empty-trade filter 和 bulk vendor services 默认关闭。
- [ ] Local Wiki、设计保留的 markers、cooking hints 和 stop-reason 提示符合文档默认值。
- [ ] `Write debug log entries` 默认开启且可关闭。
- [ ] `Mirror log entries to Player.log` 默认开启且可关闭。
- [ ] 关闭日志开关不会改变功能 gate 或安全检查。
- [ ] 从旧版升级时，已有有效 Local 设置不会被 fresh-install 默认值覆盖。

## 5. 菜单与恢复入口

- [ ] 主菜单没有 `Testing / debug / uninstall`。
- [ ] Information 菜单没有 inventory dump。
- [ ] 现代 TradeScreen 没有 `Debug Dump`。
- [ ] Status/config 没有 `Clear log`。
- [ ] 没有独立 footprint-audit 入口。
- [ ] Equipment maintenance 没有 `Run unload all`，而是分别显示 `Eject ammunition...` 与 `Eject power cells...`。
- [ ] Equipment maintenance 说明明确写出不会清空、倾倒或转移物品内液体，两个入口均在动作前显示预览并确认。
- [ ] Tidy Pack 恰好只有 `Auto tidy after rest`、`Run tidy pack`、`Back`。
- [ ] `Notes / safety -> Prepare uninstall` 可用。
- [ ] Prepare uninstall 选择 No 时不清理、不写完成报告。
- [ ] Prepare uninstall 选择 Yes 时执行 loaded-scope 清理和 audit。
- [ ] Master switch 关闭时，状态、路径、配置恢复和 Prepare uninstall 仍可使用。

## 6. 自动拾取与区域拾取

- [ ] 匹配 enabled pickup rule 的物品可被原版 autoget 拾取。
- [ ] 不匹配规则的物品不拾取。
- [ ] deny 规则始终优先。
- [ ] 原版或其他 Mod 的 `CanAutoget=false` 始终优先。
- [ ] 玩家丢下物品按 `PickupPlayerDropped` toggle 决定。
- [ ] 液体容器按 `PickupLiquidContainers` toggle 决定。
- [ ] 超重、背包限制、危险敌人和动作中断正确停止。
- [ ] 普通格路径通过。
- [ ] adjacent 路径通过。
- [ ] `AutogetOnly / GetAdjacentAction` 路径通过。
- [ ] 同一物品不会重复决策或重复消耗行动。
- [ ] Nearby Pickup Preview 与 Run 的候选一致。
- [ ] Zone Pickup Preview 与 Run 的候选一致。
- [ ] stale、移动、消失或 holder 改变的候选安全跳过。
- [ ] 100+ targets 的扫描和路径计算保持有界。
- [ ] 日志能区分规则加载、候选、跳过和失败原因，且不会每回合重复加载稳定规则。

## 7. 自动购买与出售

- [ ] Sell Preview 显示正确玩家侧候选。
- [ ] Run Sell 只选择候选，绝不自动确认 Offer。
- [ ] Buy Preview 显示正确商人侧候选。
- [ ] Run Buy 只选择候选，绝不自动确认 Offer。
- [ ] `QudAutopilot_RunSell` 自定义 Trade-layer 键位工作。
- [ ] 现代 Trade UI 通过。
- [ ] 经典 Trade UI 通过。
- [ ] reserve water 正确生效。
- [ ] overweight allowance 正确生效。
- [ ] 余额不足、物品消失、商人变化和 UI refresh 安全处理。
- [ ] empty-trade filter 默认关闭。
- [ ] empty-trade filter 开启后只收紧真正没有可交易物品的商人。
- [ ] Repair all / Recharge all 默认关闭且没有默认键。
- [ ] 开启 bulk vendor services 后，preview、总价确认、支付和逐项提交正确。
- [ ] 批量服务余额不足或中途失败时停止并报告 possible-partial，不伪造整批回滚。
- [ ] Shopping List、Zone Loot List 及相关 Workshop Mod 单独/共存边界通过。
- [ ] 交易日志不会重复扫描或泄露不必要的未鉴定信息。

## 8. Tidy Pack 与液体

- [ ] 手动 `Run tidy pack` 正常执行。
- [ ] `r` 有效休息结束后触发一次。
- [ ] `r+` 有效休息结束后触发一次。
- [ ] `z` 有效休息结束后触发一次。
- [ ] zone change 不触发 Tidy。
- [ ] Wait、Wait N、Make Camp、取消和零回合休息不误触发。
- [ ] 威胁、正伤害或 busy AutoAct 时不延迟误跑。
- [ ] 固定 18 种普通原版纯液体覆盖至少一个正例，并逐类补齐矩阵。
- [ ] `acid/lava/neutronflux/warmstatic` 全部跳过。
- [ ] 五种特殊液体全部跳过。
- [ ] mixed、unknown、新 vanilla 和 Mod 液体全部跳过。
- [ ] socketed/functional 对象只显示 skip，不增加 planned transfer。
- [ ] 松脱原版液体 cell 只能作为 target，不能作为 source。
- [ ] Preview 只显示 Run 真正可提交的 transfer 计划。
- [ ] Safe Stack 与液体整理分别报告，液体对象不进入 Safe Stack。

## 9. Charge、Reload 与 Disassembly

- [ ] Auto Charge warm turns 不重复加载稳定 rules/profile/settings。
- [ ] 修改规则内容后只建立一次新 cache generation。
- [ ] 切换 profile 后只建立一次新 cache generation。
- [ ] 修改 automation settings 后只建立一次新 cache generation。
- [ ] 每个 player turn 最多提交一个后台 Replace Cell action。
- [ ] missing、empty 和 low-charge target 行为正确。
- [ ] compatibility、veto、EMP、损坏、锈蚀、能量和 partial 情况安全停止。
- [ ] Auto Reload 与手动 reload 使用原版链且不会重复动作。
- [ ] 原版自动拆解开关关闭时，标准 Scrap 不由自动链拆解。
- [ ] 原版自动拆解开关开启时，标准 Scrap 无需规则。
- [ ] 非 Scrap 只接受 exact runtime Blueprint。
- [ ] important、任务、未鉴定、装备、植入和含内容物对象全部跳过。
- [ ] 外部 JSON 不能绕过拆解硬保护。

## 10. 其他功能与兼容性

- [ ] Local Wiki 已鉴定物品路径通过。
- [ ] 未鉴定物品默认无 spoiler 泄漏。
- [ ] spoiler toggle 开启后显示明确 `[SPOILER]`。
- [ ] modern/classic inventory UI 返回行为正常。
- [ ] Mass Psychometry cancel、confused、cooldown、RD 和集合变化通过。
- [ ] markers、journal note、cleanup 和跨 GameID 行为通过。
- [ ] Autoexplore 普通、adjacent 和 AutogetOnly 三路径通过。
- [ ] Auto-dig 两次 bump、装备槽、能量、Drill、墙/门/creature 通过。
- [ ] Watervine 和 blocked-path 消息过滤单独/共存通过。
- [ ] 兼容表中列出的 Workshop Mod 分别完成单独、共存、关闭和卸载测试。

## 11. 弹药 / 电池弹出发布门

当前工作区已恢复两个独立确认入口，但以下项目通过前不得推进 Public：

- [ ] `Eject ammunition...` preview/run 只规划 ammo；`Eject power cells...` preview/run 只规划 cell；No 不提交任何原版动作。
- [ ] 非空 Magnetic Bottle + neutron flux 在弹出电池 preview/run 中硬跳过，液体体积、组成和 holder 不变。
- [ ] 普通、危险、mixed、unknown 与 Mod 液体目标/payload 均硬跳过；空 `LiquidVolume` 不会仅因“可装液体”而误判为非空。
- [ ] 外部 `unload.json` 的 ammo/cell/equipped 规则均不能绕过液体 hard-skip。
- [ ] 准备多个同 Blueprint、不同 ammo/cell/空槽且可能弹出后合堆的对象；已有空 peer 时在原版动作前跳过。
- [ ] 记录原版返回值、container 最终状态、payload holder、对象 ID、能量和事件。
- [ ] 复现或排除预期保护之外的 container invalid/graveyard 合堆边缘。
- [ ] 复现或排除现代 inventory drag/end-drag 越界，并确认 UI 不保留陈旧行。
- [ ] 原版 false/veto/异常与最低后置观察失败均首错停批、保留此前完成项并报告 possible-partial。

## 12. 保存与物理卸载

- [ ] 默认设置 disposable save：启用、保存、禁用、加载、行动、换区、保存、重载。
- [ ] journal-note disposable save：关闭 toggle、清理 note、保存并重复禁用流程。
- [ ] 旧 listener/Local Wiki/Digging 风险 disposable save：运行 Prepare uninstall 后重复流程。
- [ ] 物理移走 Mod 后，三类存档均可加载、行动、换区、保存和重载。
- [ ] 回访旧 zone。
- [ ] 重装 Mod 后再次加载相同存档。
- [ ] 不把 loaded-scope footprint audit 当作物理卸载通过证据。

## 13. 日志与性能维护

- [ ] 为默认开启的外部日志增加大小上限或轮转策略。
- [ ] 验证 Warn、Error、exception 和多行报告不会被去重吞掉。
- [ ] 验证关闭 Player.log mirror 后 Error 仍可见。
- [ ] 检查打开主菜单是否重复执行 migration/config/bootstrap。
- [ ] 若仍有重复 I/O，缓存已完成的 recovery 初始化并保留显式 reload 路径。
- [ ] 长时间 Autoget、Auto Charge、Autoexplore 和 Tidy 不产生无限增长的重复日志。

## 14. Workshop 发布素材

- [ ] 制作 `preview.png`，建议 512×512 清晰方图。
- [ ] 编写 Workshop 中文介绍。
- [ ] 编写 Workshop 英文介绍或明确仅支持中文。
- [ ] 列出主要功能、保守默认值和不会自动确认交易等安全边界。
- [ ] 列出支持的游戏 build。
- [ ] 列出已验证和待验证的兼容 Mod。
- [ ] 编写 0.1.0 changelog。
- [ ] 决定是否添加 LICENSE。
- [ ] 确认 manifest 标题、版本、作者、描述和 tags。
- [ ] 最终提交后创建 `v0.1.0` Git tag。

## 15. Clean staging

当前开发目录约 24 MB，包含 `.git`、Tools 和 build artifacts，禁止直接上传。

- [ ] 建立独立 staging。
- [ ] staging 包含 `manifest.json`。
- [ ] staging 包含 `Scripts/`。
- [ ] staging 包含 `XML/`。
- [ ] staging 包含 `Config/rules/`。
- [ ] staging 只包含选定的玩家文档。
- [ ] staging 包含 `preview.png`。
- [ ] 首次创建 Workshop item 后保存 uploader 生成的 `workshop.json`。
- [ ] 排除 `.git`、`.gitignore`、`.DS_Store`。
- [ ] 排除整个 `Tools/`。
- [ ] 排除所有 `bin/obj/DLL/PDB`。
- [ ] 排除 Local state、日志、migration 和 backups。
- [ ] 排除内部 Validation、pipeline 和开发 bug report，除非明确决定公开。
- [ ] 核对 staging 文件清单与包体大小。

## 16. Private Workshop 回测

- [ ] 从 Steam 正常启动游戏，确认 Steam API 已连接。
- [ ] 不使用当前缺少 appID 的直接 Rosetta 启动方式上传。
- [ ] 在游戏 Workshop uploader 中创建 item。
- [ ] Visibility 先设为 Private。
- [ ] 填写标题、描述、tags、preview 和 changelist。
- [ ] 可靠保存 `workshop.json` 与 WorkshopId。
- [ ] 上传 clean staging。
- [ ] 订阅自己的 Workshop item。
- [ ] 暂时移开本地开发副本，避免两个相同 Mod ID。
- [ ] 用纯 Workshop artifact 完成 compile/load、菜单、配置初始化、保存/重载 smoke。
- [ ] 检查订阅包没有 Tools、DLL/PDB、个人路径、Local 状态或日志。
- [ ] 修复发现的问题并重新上传 Private。
- [ ] 全部发布门满足后再改为 Public。

## 17. 测试记录模板

```text
测试 ID：
日期和时区：
游戏 build / Unity：
mod commit：
测试存档类型：
启用的其他 Mod：
配置 snapshot / 文件 hash：
角色、zone、对象 Blueprint：
操作与输入：
预期：
实际：
日志位置：
结果：pass / fail / blocked / needs retest / note only
备注：
```

只有带明确环境、输入、预期、实际和日志的记录才能升级为 `verified`。源码存在、编译成功、旧日志或口头观察不能自动视为功能通过。
