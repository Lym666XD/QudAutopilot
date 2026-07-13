# Qud Autopilot 开发目标

更新日期：2026-07-13

目标：把常用自动化和 QoL 集中到统一菜单与外部规则，同时保持 vanilla veto、可解释动作和硬卸载能力。

## 不变原则

1. 默认不向存档写入 Qud Autopilot 自定义 object、part、effect、ability、game system 或 blueprint。
2. 可变规则、设置、日志、测试记录和 per-GameID 状态位于 `DataManager.LocalPath("QudAutopilot")`。
3. 买卖只选择候选，不自动确认；批量对象动作逐项委托原版事务。
4. false/异常/状态漂移时停止并报告，不手写强于 vanilla 的 rollback。
5. 自动化可预览、可解释、可中断；一次 scheduler callback 最多一个耗能动作。
6. 未知配置、未知液体、未知 API 目标和 Harmony 漂移 fail-closed/fail-open 为无自动化，而不是猜测执行。
7. loaded-scope audit 不替代物理移除后的存档矩阵。

## 当前基线

- `main` / `5192084` 已真实完成 66-script compile、Harmony、Commands XML、bootstrap、item-event autoget hook 命中和后续保存。
- 当前 session 没有旧 by-ref wrapper、RunSegment、MODERROR 或 Qud Autopilot Warn/Error。
- 自动验证为 606/606。
- 这些证据关闭 loader/runtime crash smoke，不关闭 Autoexplore、Disassembly、Trade 的行为矩阵。

## 当前模块

| 模块 | 状态 | 活跃缺口 |
|---|---|---|
| 入口/菜单 | runtime smoke pass | 菜单仅在受影响功能改动后回归。 |
| 配置/迁移 | implemented；逐文件幂等 | 发布前做空 Local/升级 Local bootstrap；低层 fault injection 由 harness 维护。 |
| Autoget/Pickup | hook runtime smoke pass | 普通/adjacent/AutogetOnly、vanilla/其他 mod veto、topology/energy/100 targets。 |
| 自动拆解 | implemented | 完整 Preview/Run、规则、bit tier、maker/quest/液体/stack/stale/energy/veto/其他 mod 实测。 |
| 买卖/Zone Trade | implemented | 现代/经典 UI、价格/水/负重、选择不确认、stale/UI refresh、Workshop 共存。 |
| 商人服务 | implemented；默认关闭 | 现代 TradeScreen 维修/充能价格、Count、partial、输入和共存。 |
| Charge/Unload/Reload | basic runtime observed / implemented | 高价值 cell 策略、veto/能量/事件/partial 完整矩阵。 |
| 液体/Tidy | 当前六种纯液体；zone/rest runtime smoke | 当前事务矩阵；未来 18 种 known-safe 扩展另行批准。 |
| Safe Stack | implemented | vanilla veto/目标选择/partial gameplay。 |
| Wiki/Psychometry | implemented | modern/classic、未鉴定、Reality Distortion、Sundries、recipe save。 |
| Markers/Journal | implemented；notes 默认关闭 | 可靠信号正负例、跨 GameID、清理与物理卸载。 |
| 消息过滤 | implemented；默认关闭 | Watervine/blocked-path UI、Workshop 和长时性能。 |
| Autoexplore | crash hotfix smoke pass | 三入口、stop reason、prep、100 turns、其他 mod。 |
| Auto-dig | two-bump vanilla fallback implemented | 装备槽、墙/门/creature、能量/Drill/EMP、Workshop/卸载。 |
| 安全/卸载 | implemented tooling | 三类 disable/physical remove/reinstall save。 |

## 近期顺序

1. 完成 Autoexplore runtime paths 与 veto。
2. 完成 Disassembly action matrix。
3. 完成 Trade buy/sell/Zone/vendor matrix。
4. 完成三类物理卸载存档。
5. 讨论并批准 known-safe pure-liquid 扩展；本轮只有文档。
6. 缓存 materialized charge rules，消除每回合重复日志/分配，不改变事务语义。

## 未来方向

### QudAutopilot 内

- 18 个已知普通纯液体的版本化分类扩展；四种危险、五种特殊液体和未知/mod liquid 跳过。
- Auto Charge 规则 cache 与无变化 report 降噪。
- 已有规则 UI 的简化，不增加隐式默认动作。

### 独立项目

- `qudtweaker:appearance` 属于 QudTweaker，只写 vanilla Render。
- 低打扰/敌意调整必须新建独立 mod；不并入 QudAutopilot。

## 暂不做

- 自动战斗。
- ammo recovery。
- 混合液体合并。
- 自动确认交易。
- Steam Deck 特化。
- 网络 Wiki 依赖。
- 默认写 journal note。
- 全局 hostility/feeling 修改。

## 文档分工

- `README.md`：项目入口和当前状态。
- `UserGuide.zh-CN.md`：玩家用法。
- `RulesAndPipelines.zh-CN.md`：当前规则/事务语义。
- `TestPlan.zh-CN.md`：活跃实机矩阵。
- `Milestones.zh-CN.md`：状态和发布门。
- `FutureWork.zh-CN.md`：未授权的研究路线。
- `ValidationResults.zh-CN.md`：唯一证据档案。
- `ValidationBaseline.zh-CN.md`：不可变起点。
- `SafetyRefactorPlan.zh-CN.md` / `MaintainabilityAudit.zh-CN.md`：压缩后的历史决策与回滚边界。
- `WorkshopModSurvey.zh-CN.md`：相关 Workshop 兼容边界。
- `Uninstall.zh-CN.md`：存档脚印和移除步骤。
