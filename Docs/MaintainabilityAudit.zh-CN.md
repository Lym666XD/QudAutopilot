# Qud Autopilot 维护性审计（历史摘要）

更新日期：2026-07-13

本文保留 2026-07-12 “是否过度追求安全/原子化”复审的根因和不可回退边界。逐 Batch 行数、重复 harness 计数和已经完成的实施流水账已删除；当前结果见 `ValidationResults.zh-CN.md`。

审计锚点：`9e65136`。结论一直是前向小步简化，不整体 revert。

## 1. 总结

必须保留：

- Local 外置配置、严格 schema、来源 SHA 和单文件原子写；
- vanilla capability/veto；
- 默认无自定义存档类型；
- 精确 backup 与用户修改文件保护；
- 一次原版动作、首错停批和 partial 报告。

已经删除或简化：

- 多文件“全局原子”迁移假象；
- liquid 字段 snapshot/rollback/process lock；
- 游戏对象事务的重复 guard 和手写恢复；
- 多处重复 settings/safety/hostile 扫描；
- loader 对整个仓库的递归编译；
- Autoexplore by-ref 方法级 wrapper。

## 2. 历史问题与处理

| ID | 根因 | 最终处理 |
|---|---|---|
| M-01 | 发布 liquids 指纹漂移会把 fresh install 当用户冲突 | 校正 packaged fingerprint；逐文件初始化不依赖 marker。 |
| M-02 | settings/migration readiness 在热路径重复解析 | settings 发布为私有 generation；repository 按 path+kind 缓存；request 使用单一 snapshot。 |
| M-03 | 全局迁移状态机无法提供宣称的多文件原子性 | 改为逐文件幂等；有效 Local 权威；故障隔离。 |
| M-04 | primary 已提交后 LKG 失败仍报告写入失败 | primary/LKG 结果分离，LKG 为 best effort。 |
| M-05 | liquid rollback 会覆盖 vanilla/其他 mod 已提交结果并可能锁死模块 | 一笔一次 `MixWith`；无字段 rollback/进程锁；possible-partial 后停批。 |
| M-06 | Charge/Safe Stack/Unload 为强后置条件牺牲功能和兼容 | 按 vanilla 风险等价委托；最小最终状态观察；不手写逆事务。 |
| M-07 | Batch 4A 基本边界正确，整体重写收益低 | 保留原结构，只修玩家扫描根、Count、事件和部分完成语义。 |
| M-08 | manifest 默认扫描根把 Tools/obj 纳入游戏编译 | `Directories` 固定为 `Scripts`、`XML`。 |
| M-09 | by-ref Autoexplore Harmony wrapper 在 Rosetta/Mono 卡死 | 改为单一 value-parameter item-event hook。 |
| M-10 | 拆解同时维护 advanced rules、bits/tier、ScrapToggle normalization 和独立 pickup trigger，产品边界不可预测 | 保留原版自动链；标准 Scrap + external exact Blueprint；硬保护集中在一个 selector，旧 exact-only 规则一次性迁移。 |

## 3. 原版风险等价

“风险等价”不是忽略错误：

1. 调用前仍验证对象、holder、规则、safety context 和必要原版 capability。
2. 每件/每笔只调用一次原版事务。
3. 调用后只观察决定成功所必需的最小状态。
4. false、异常或最小状态不符时停止后续批次。
5. 已经形成的 vanilla partial 保留并准确报告；不直接写 Count、socket、liquid composition、energy 或 holder 伪造恢复。

配置文件不采用这套宽松边界；配置仍要求精确 backup、schema、来源冲突检查和单文件原子 replace。

## 4. 当前维护性观察

### Auto Charge rule hot path

真实 66-script 会话中，外部 logger 压缩了 3295 条重复的“charge rules 为 0”调用。没有证据表明每次都重新读磁盘，但源码仍会在每个 player turn 反序列化/物化 rule file 并进入日志层。

未来优化目标：

- 缓存按 `path + schema kind + content SHA + profile` 得到的 immutable materialized rule set；
- settings/rule generation 改变或显式 reload 时整体失效；
- 空规则也缓存；
- 只有 generation 改变或真实 action/report 时记录日志；
- 不改变任何 cell 选择或事务语义。

### Tidy 日志

真实会话 18 次 zone + 1 次 rest 均按当前产品规则触发，不是 pickup 回归。每次完整输出 inventory/liquid/stack 报告会增加日志体积；未来可把“无变化”压成单行，同时保留 partial/skip 诊断。

### 安全纯液体边界

不能用 `isValidLiquid` 代替固定产品边界。原版 danger flag 会漏掉 warm static，`SafeContainer` 只说明材质兼容，也不能识别任务/永久效果液体。当前实现因此使用 18 个 known ID + 预期本体类型，并在规划前排除危险、特殊、mixed、unknown、mod 和同-ID replacement。完整运行语义见 `RulesAndPipelines.zh-CN.md`；实机门见 `TestPlan.zh-CN.md`。

## 5. 不应回滚的边界

- 不恢复全局迁移生死开关。
- 不恢复 liquid caller split、字段 rollback 或 process lock。
- 不恢复手写 socket/cell/count/energy 转移。
- 不恢复 `CanAutoget` 或全局 `ShouldAutoget` patch。
- 不恢复给玩家添加 Digging/custom listener 的 Auto-dig。
- 不恢复 manifest 根目录扫描。
- 不恢复 by-ref Autoexplore method wrapper。
- 不用性能优化绕开 config conflict、vanilla veto、GameID 隔离或卸载约束。

## 6. 复审方式

维护性修改应单独提交并回答：

1. 删除的是重复计算/日志/guard，还是必要能力检查？
2. 是否改变 vanilla action 次数、能量、对象 holder 或选择顺序？
3. cache 的 key 和失效条件是否覆盖 content SHA、profile、settings generation 和 GameID？
4. 异常后是否会重试、重复提交或把 partial 误报为零修改？
5. 是否新增存档自定义类型？
6. TestPlan 中受影响的实机矩阵是否仍保留？
