# Qud Autopilot 使用说明

更新日期：2026-07-11

## 快速开始

1. 在 Key Mapping 里绑定主入口：
   - `QudAutopilot_OpenMenu`
   - 分类：`Mod: Qud Autopilot`
2. 打开主菜单，先运行：
   - `Initialize/check config`
   - `Show config/log paths`
   - `Show status`
3. 需要交易界面内一键选择待售物时，可额外绑定：
   - `QudAutopilot_RunSell`
   - 只在 Trade UI 中选择候选，不自动确认交易。

大部分功能都在主菜单里，不再建议绑定大量独立 keybind。

Options 只保留总开关、安全、日志/诊断和扫描范围等 8 个全局项；拾取、拆解、装备维护、Wiki、notes 和探索行为由主菜单写入外部 `automation_settings.json`。总开关关闭时，gameplay patch 必须停止；状态、配置、诊断、note 清理和卸载准备入口仍可使用。

## 菜单分组

- `Status / config`：状态、路径、profile、设置。
- `Pickup / zone loot`：附近拾取、区域拾取、区域战利品浏览、拾取规则。
- `Disassembly`：拆解 preview/run、拆解规则。
- `Trade / buy / sell`：出售/购买候选、Zone Trade、交易规则。
- `Equipment maintenance`：装弹、换 cell、卸载、Psychometry prompt。
- `Tidy pack`：液体集中 + Safe Stack。
- `Information / wiki`：本地 XML 面板、物品 action、importance markers。
- `Explore`：autoexplore prep、远处 hostile 忽略、auto-dig 安全暂停开关。
- `Notes / safety`：journal note、安全报告、卸载审计。
- `Testing / debug / uninstall`：debug dump、test matrix、prepare uninstall。

## 配置和日志

重要路径：

- 规则：`Local/QudAutopilot/rules/*.json`
- 菜单状态：`Local/QudAutopilot/state/*.json`
- 按存档隔离的索引：`Local/QudAutopilot/state/<GameID>/*.json`
- 日志：`Local/QudAutopilot/logs/QudAutopilot.log`
- 测试记录/导出：`Local/QudAutopilot/validation/`

`Local` 是 Caves of Qud 的本地数据目录，由 `DataManager.LocalPath("QudAutopilot")` 在游戏初始化后解析。主菜单的 `Show config/log paths` 会显示本机绝对路径。mod 目录的 `Config/README.zh-CN.md` 只是只读位置说明。

JSON 写错时，对应模块会标记 `safe-paused`，不会自动换成更宽的默认配置或 LKG 后继续执行。写入使用同目录临时文件、原子替换和备份；LKG 只能由玩家明确恢复。编辑 JSON 后通常不需要重启游戏，下一次动作会捕获一份经过验证的固定 snapshot。

旧版本升级若出现 ambiguous 文件，先看 Status / config 里的 `Review/approve pending legacy migration`。确认只绑定报告中当前 SHA-256；未来发生变化的文件必须重新确认，目标冲突时不会覆盖。

## 规则怎么用

玩家真正需要设置规则的系统只有三类：

- 自动拾取 / 区域拾取
- 自动拆解
- 自动购买 / 自动出售

简化规则在菜单里编辑，只支持：

- `blueprint`
- `bits`
- `tier`

非空字段之间是 AND，同一字段多个值是 OR。只填 tier 会非常宽，测试时不建议单独使用。

高级规则在：

- `Local/QudAutopilot/rules/autoget.json`
- `Local/QudAutopilot/rules/disassemble.json`
- `Local/QudAutopilot/rules/sell.json`
- `Local/QudAutopilot/rules/buy.json`

详细语义见 `Docs/RulesAndPipelines.zh-CN.md`。

## 常用模块

### 自动拾取

可执行：

- `Preview nearby pickup`
- `Run nearby pickup`
- `Preview zone pickup`
- `Run zone pickup`
- `Browse/sort zone loot`

默认跳过：

- owned 物品
- important/任务物
- 容器内物品
- 生物
- stasis/temporary
- 玩家刚丢下的物品
- 超重后不允许拾取的物品

`PickupPlayerDropped` 只会放开玩家主动运行并确认的 Nearby/Zone Pickup；它不会改变原版 autoget 对刚丢下物品的 veto。建议只在精确规则下开启。

Nearby 与 Zone Pickup 都是逐回合动作：每个调度回调最多拿一堆、移动一步或打开一扇门。相邻拾取会先走原版可交互 topology 判定；区域拾取不会自动挖墙，也不会在一次回调里既拾取又移动。敌人出现、总开关关闭、配置失效或玩家取消时会结束并清理本次路径状态。

### 自动拆解

可执行：

- `Preview disassembly`
- `Run disassembly`

默认跳过：

- 装备/植入物
- important/任务物
- 非空液体容器
- 不可拆解物
- 玩家制作/带 makers mark 物品
- 最高 bit tier 超过限制的物品

`MaxHighestBitTier` 是最重要的拆解保护。

`Auto-disassemble after pickup` 的旧同步批量链当前 `safe-paused`：它会提示玩家改用手动 `Run disassembly`，不会从 pickup 的结束回调连续提交多次耗能动作。手动拆解功能仍保留；后续只有在独立单步调度器完成后才会恢复这个自动触发。

### 自动交易

Trade UI 中：

- `Preview vendor junk`
- `Select vendor junk`
- `Preview buy candidates`
- `Select buy candidates`

Zone 中：

- `Browse Qud Autopilot zone trade`

交易模块只选择候选，不自动确认 `Offer`。成交前玩家必须自己看 totals 和水量。

### 装备维护

- 空枪射击可触发反应式 reload。
- Charge preview 仍会列出缺失/空/临界低电量设备和候选 cell。
- `Run charge maintenance once` 与后台自动换 cell 已改为每次最多提交一个原版 Replace Cell action；不会由 mod 预拆 cell stack、直接写 socket 或额外消耗能量。只有最终 socket 确实装入所选 cell 才计为完成。
- 原版本体的 replacement 不是强原子事务：极端 veto/异常可能已经拆下旧 cell 却没有装入新 cell。遇到这种情况，Qud Autopilot 会停止并写明最终状态，不自动重试或手写复原。
- 低电量阈值和“更换后至少增加多少百分点”可在 Equipment maintenance 菜单设置，范围 0–100%。
- `Unload all` 只处理规则允许的 ammo/cell，默认跳过装备；为遵守一次一动作，每次点击最多卸载一个 ammo stack 或一个 cell，需要时可再次运行。
- Ammo 走完整原版 unload action。Cell 使用原版无 UI remove 子事务，保留 remove veto、原版能量和堆叠；但不会发送 Replace Cell 菜单外层的 cell-changed/after-inventory-action 事件，依赖这些事件的其他 mod 仍需兼容测试。

### Tidy Pack

`Run Tidy Pack once` 当前：

1. 只整理 `water`、`blood`、`oil`、`honey`、`cider`、`acid` 六种纯液体；其他液体完全跳过，不出现在 transfer 计划中。
2. 每笔 common-liquid transfer 只提交一次原版 `MixWith`，并检查体积、组成、对象数和容器上下文。普通容器可作 source/target；受限 liquid-fueled cell 只作 target，socketed 或功能性/自定义 liquid 对象不执行。
3. 液体步骤成功或没有动作后，再对保守候选调用原版 Safe Stack。若液体事务 blocked，本次不会继续 stack；若回滚失败，后续 liquid transfer 在重启游戏前保持 `safe-paused`。

液体 preview 仍可使用，并会标明仅预览/仅目标的容器。Safe Stack 会跳过 data disk、未识别 artifact、液体容器、普通容器、有 cell 的物品；它不直接改 stack Count。

上述 Batch 4 路径已通过编译和 40/40 静态/IL 断言，但尚未在游戏内完成 veto、事件、能量、原版 partial-failure 与 liquid fault-injection 矩阵；当前状态是 `implemented`，不是 gameplay `verified`。

旧的 `Auto tidy after Qud Autopilot pickup` 已退役。手动按钮保留，默认关闭的 `Auto tidy after zone change or rest` toggle 已写入 settings v2；Batch 8 的 zone/rest 事件调度尚未实现，因此当前不会自动触发，也不会误用旧 pickup 值开启它。

### 本地 XML / Wiki

`Local wiki/XML item action` 开启后，物品 action/context menu 会出现：

`open local wiki/XML panel`

这个面板只读本地 runtime object、blueprint 和 XML 数据，不访问网络 wiki，不修改物品。

菜单已有默认关闭的 `Allow full wiki/XML for unidentified items (spoiler)`。当前只完成了设置迁移、警告确认和 inventory command 的无持久属性处理；在 Batch 6 三层披露门实现前，未鉴定物品边界仍是 `known limitation`。不希望剧透时请暂时关闭整个 `Local wiki/XML item action`，不要把子开关为 No 当作已经完成的防泄露证明。

旧版 Local Wiki inventory action 可能留下原版 bookkeeping 属性。新 handler 在原版处理前消费命令，不再新增这些属性；`Prepare uninstall` 会清理当前 loaded scope 内的旧属性。

### Importance Markers

显示名里会临时加标记，不保存到物品：

- `[unread]`：未读书。
- `[unlearned]`：未学 data disk。
- `[low N%]`：低电量 cell。
- `[important]`：重要目标。
- `[legendary]`：传奇/hero 信号。
- `[ritual]`：水仪式 NPC。
- `[merchant]`：商人。
- `[quest]`：任务对象。
- `[trainer]`：稳定训练者信号。
- `[restocks]`：会补货商人。

### Journal Note

以下功能默认关闭，因为会写原版 journal note：

- `Record important target journal notes`
- `Record current location journal note`

Important-target 新 note 创建当前额外处于 `safe-paused`，避免 display-name 递归；preview、index 和既有 note 清理仍可用。Current-location note 未使用该危险 display 路径，仍按原开关工作。启用过后，卸载前用对应菜单清理 Qud Autopilot note。

### Psychometry

`Mass psychometry prompt` 开启后，玩家主动使用原版 Psychometry 时，会询问是否批量处理背包内有效 artifact。

它不添加 Qud Autopilot 自定义 part，但会像原版 Psychometry 一样改变角色已学 recipe 状态。

当前批量路径尚未完成 Batch 6 的原版 activation/cooldown/Reality Distortion 回归；严格测试期间建议关闭该 prompt。

### Protected Storage

Protected Storage 已退役。运行时 hook、active state path 和新文件创建均已移除；旧文件只保留在迁移备份中，不会重新激活。

### Autoexplore / Auto-dig

已实现：

- 远处非追击的额外感官 hostile 不打断 autoexplore。
- 显示 autoexplore stop reason。
- autoexplore 前可做轻量 reload/pickup/inventory hint。

若 prep 找到附近拾取候选，它会先启动逐回合 pickup 并消费当前这次 `CmdAutoExplore`；拾取结束后需要玩家再次启动 autoexplore。这个自动 prep 路径永远不采用 `PickupPlayerDropped` consent，不会自动捡回玩家故意丢下的物品。

auto-dig 当前安全暂停：

- 只检测背包/装备中的 `Drill` 工具并写日志。
- 不再 patch `PathAsBurrower`。
- 不再临时添加 `Digging` part。
- 真正撞墙挖掘动作待实现。

## macOS / Harmony

Apple Silicon 原生启动如果出现 `mprotect returned EACCES`，Harmony patch 可能失效。测试本 mod 时优先用 Rosetta/x86_64 启动，并确认 `Player.log` 没有 `MODERROR [Qud Autopilot]`。

无图形 batch 启动只能检查 mod 加载，不能替代实际进游戏测试。

## 卸载

卸载前：

1. 关闭可选 journal note。
2. 清理 Qud Autopilot 重要目标/位置 note。
3. 运行 `Prepare uninstall`。
4. 确认 audit 没有 Qud Autopilot 自定义 part/effect/system/object。
5. 保存、退出、禁用或删除 mod。

详细步骤见 `Docs/Uninstall.zh-CN.md`。
