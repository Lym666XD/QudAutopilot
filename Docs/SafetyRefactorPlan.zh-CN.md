# Qud Autopilot 安全修复与重构方案

- 更新日期：2026-07-12
- 文档状态：实施中；Batch 0–8A 已完成静态/隔离实现，旧 65-script build 已完成真实加载/Harmony/menu/save 与一次 zone-triggered Tidy smoke。当前 66-script Autoexplore hotfix 编译及 30/30 专用 harness 通过，修复后的真实探索、完整 gameplay/save/卸载矩阵仍需受控回归
- 基线提交：`90058f8 Simplify QudAutopilot documentation`
- 历史方案分支：`audit/safety-refactor-plan`
- 历史实施分支：`refactor/safety-hardening`
- 当前游戏测试分支：`main`

## 1. 文档目的

本文档把 2026-07-11 严格代码审计中确认的问题整理为可讨论、可分批实施、可验收的修复计划。

本文档确定：

- 哪些行为已经被代码、本体 API、日志或配置证据确认；
- 哪些问题必须先修，才能继续增加功能；
- 每项修复不能突破哪些存档安全边界；
- 修复完成后应如何证明它没有绕过原版规则、损坏物品或向存档留下自定义依赖；
- 已确认的产品行为、回退路径与默认值。

本文档本身不授权启动游戏、修改存档、删除用户配置、发布或推送代码。实际实施仍按小批次说明、验证和确认。

## 2. 审计结论

Qud Autopilot 的总体方向可以保留：运行时主要通过 Harmony、外部 JSON 和原版对象 API 工作；当前活跃实现没有主动向玩家添加自定义 part、effect、activated ability 或 game system。Auto-dig 已从旧的 part/ability 方案收口为原版 `AutoEquip`/下一次 bump 回退，不保存自定义上下文；不安全的 contextual attack 仍不可达。

但是，当前实现存在一组高优先级边界问题：

- 个别模块会把原版明确拒绝的动作重新判定为允许；
- 个别库存操作绕过原版事务 API，异常时缺少完整回滚；
- 若启用可选 journal note，显示名称路径存在递归崩溃风险；
- 命令和敌人感知 patch 的作用域比功能名称暗示的更广；
- 受 Git 跟踪的默认规则混入了已启用的个人测试规则；
- UI、外部设置、Options 和测试文档之间已经出现多处状态不一致；
- 高频路径反复读取磁盘、扫描区域和重新解析相同规则。

因此，当前建议的发布判断为：

> 在 P0 安全问题完成修复和回归测试前，不新增自动化功能，不将当前版本视为可发布版本。

### 2.1 快速审阅索引

建议先审阅下表和第 12 节的已确认产品决策，再阅读各问题的完整证据与验收标准。

| ID | 问题 | 首选处理批次 |
|---|---|---|
| P0-01 | 发布模板混入启用的个人规则 | Batch 1 |
| P0-02 | Autoget 覆盖原版 `CanAutoget=false` | Batch 3 |
| P0-03 | 自动换电池绕过原版事务 | Batch 0A 封锁；Batch 4 修复 |
| P0-04 | Display marker / journal note 递归 | Batch 0A 封锁；Batch 5 修复 |
| P0-05 | CommandEvent 双重拦截与总开关不完整 | Batch 2 |
| P0-06 | Pickup 隔墙、动作预算和退出清理 | Batch 3 |
| P0-07 | Zone Trade 商人信号过宽 | Batch 5 |
| P0-08 | Autoexplore hostile patch 作用域过宽 | Batch 2 |
| P0-09 | 空/缺字段规则可能 fail open 为匹配全部 | Batch 0A 封锁；Batch 1 修复 |
| P0-10 | 液体 split/mix 异常路径可能不守恒 | Batch 0A 封锁；Batch 4 实现；Batch 4B 原版风险等价瘦身 |
| P0-11 | 发布 liquids 模板指纹漂移导致 fresh install 被迁移器误封锁 | Batch 4B-0 已实施 |

首次建议实施范围见第 14 节；该范围不会一次处理全部 P0，而是先建立可验证的安全基线。

### 2.2 维护性复审（2026-07-12）

以 `9e65136` 为基线的只读复审确认：Local 外置配置、严格 schema、FeatureGate、原版 veto/API 和卸载约束必须保留；但配置全局迁移状态机、液体字段级 rollback、重复 settings/safety 扫描和部分精确 postcondition 已超过原版风险模型，并造成功能退缩或第三方兼容性风险。

完整证据、保留/删除边界和四个独立实施门见 `Docs/MaintainabilityAudit.zh-CN.md`。不整体 revert 或重写旧 commit；以 `9e65136` 为回滚锚点，在后续独立小提交中前向简化。

当前进度：4B-1 已把 settings 私有发布代/编辑深拷贝、来源 SHA 冲突、显式 reload、path+kind repository cache、按需目录、并发 logger 和显式 request-scoped `SafetyContext` 落地。4B-2 已按独立提交瘦身 Liquid、Charge、Safe Stack、Unload，并保留原版事务、首错停批与 partial 报告。4B-3 已将 legacy config 改为逐文件幂等迁移，移除 Legacy Options runtime gate，并把 settings v1/v2→v3 压缩为精确原字节备份、来源 SHA 重验、纯转换与正常 validated atomic writer。Batch 5–8A 的隔离 harness 及全量编译保持通过；真实 smoke 已验证 loader/Harmony/menu/save 和一次 zone-triggered Tidy，但没有覆盖各批次的完整 gameplay 矩阵。当前 66-script Autoexplore hotfix 仍不得标记为 gameplay `verified`。

## 3. 不可妥协的设计约束

后续每一项实现都必须满足以下约束。

### 3.1 存档与卸载安全

- 不向存档写入 Qud Autopilot 自定义 object、part、effect、quest、game system 或 activated ability。
- 不为了临时动作给玩家或物品调用 `AddPart`、`RequirePart` 或等价的持久结构修改。
- 不修改地图 pathability、墙体定义或角色永久能力来模拟临时自动化。
- 可选 journal note 必须默认关闭、使用可识别的稳定前缀，并提供可验证的清理流程。
- 使用原版能力正常学会的 recipe、原版交易结果和原版拾取结果可以写入存档，但文档必须明确它们属于正常且通常不可自动回滚的原版进度。
- 外部状态不得被宣传为“完全不影响存档语义”；若它跨读档影响自动化行为，必须按游戏存档身份隔离。

### 3.2 原版规则优先

- 原版或其他 mod 返回“不可执行”时，Qud Autopilot 默认不得把结果翻转为“可以执行”。
- 尽量调用原版公开事务/API，而不是复制其中一部分逻辑。
- 无法确认完整前置条件、事件和能量消耗时，动作必须 fail closed。
- 自动化不得绕过 owned、hidden、phase、`NoAutoget`、损坏、EMP、现实扭曲或能力 cooldown 等原版限制。
- 对 Charge、Safe Stack、ammo unload 这类单次调用完整原版 action/API 的功能，验收采用“原版风险等价”：保留该入口实际提供的 veto、事件、能量和最终返回语义，不要求 mod 修复本体自身已有的非原子边界。
- Cell unload 没有无 UI 的完整 Replace Cell action；产品接受调用原版 `EnergyCellSocket.AttemptRemoveCell` 子事务。它保留该子事务的 `BeforeRemoveCell`、`CommandTakeObject`、能量和堆叠，但缺少 Replace 外层的 `BeforeReplaceCell`、`CellChangedEvent` 与 inventory-action after 事件，必须作为 `known limitation` 公开，不能描述成完整事件等价。
- 原版风险等价不允许新增手写对象移动或补偿事务；本 mod 只能在调用前收窄候选、调用后准确报告，并在异常时停止本次批次。

### 3.3 动作与回合边界

- 一个自动动作回调最多执行一个本应消耗回合的原版动作。
- 预览只读；执行时必须重新验证对象仍存在、仍属于同一上下文、仍满足安全和规则条件。
- 批量动作应能在敌人出现、玩家状态变化、路径失效或用户取消时立即停止。
- 配置文件使用单文件原子写和升级前精确备份；不把多文件迁移宣传为全局原子事务。
- 游戏对象事务采用原版风险等价：必要前置检查、逐项原版调用、首错停批和准确 partial 报告；不使用字段级 snapshot 恢复去伪造强于原版的回滚。
- 一次原版 action/API 抛错时立即停止，不继续批量动作，也不以手写逆事务扩大风险。

### 3.4 配置安全

- 配置错误必须阻止对应破坏性动作，而不是静默回退到可能更宽松的默认值。
- 发布模板与用户可变配置分离；升级不得覆盖用户规则。
- 配置写入使用临时文件、原子替换和可恢复备份。
- 热重载应基于文件版本/mtime 缓存，而不是在每个对象和每个回合重复读取。

### 3.5 可测试性

- 每个高风险模块必须有永久回归项目，不能因为“以前测过”就从 TestPlan 删除。
- 文档状态区分 `implemented`、`verified`、`known limitation`、`deferred`。
- Footprint audit 只能陈述它真正扫描到的范围，不能替代禁用/删除 mod 后的实际读档测试。

## 4. 优先级定义

| 优先级 | 定义 | 处理规则 |
|---|---|---|
| P0 | 可能绕过原版拒绝、错误移动/损坏对象、递归崩溃、污染新安装，或让总开关失效 | 先修；完成前冻结新功能 |
| P1 | 明显的功能误判、全局作用域错误、剧透旁路、配置不一致或卸载声明过度 | P0 后立即处理 |
| P2 | 高频 I/O、算法复杂度、日志噪声、UI 复杂度和维护性问题 | 在正确性稳定后优化 |
| Deferred | 当前没有足够安全 API 或不在产品范围 | 保持关闭，不用临时方案绕过 |

## 5. 已确认问题清单

### 5.1 正式修复前的临时安全封锁

部分 P0 的完整修复位于后续批次，但不能因此在数个批次期间继续暴露已知危险路径。第一次代码变更应先加入可单独回退的临时封锁：

- 在自动换电池改用原版事务前，阻止 `ExecuteReplacement` 执行；预览可以保留，但必须明确显示“安全暂停”。
- 在 display observation 重构前，阻止自动 important-target journal note 写入；note 清理入口继续可用。
- 在液体事务守恒得到验证前，阻止自动液体整理；手动入口显示已知风险，并建议保持暂停。若无法保证异常回滚，手动执行也暂时封锁。
- 在 rule schema validation 生效前，enabled 但缺少精确 action 或有效 match 的规则一律不执行。
- 临时封锁不得删除用户配置、旧 notes 或 inventory 对象，也不得写入存档中的自定义标记。

临时封锁不是功能修复，不得在 Milestones 中标记为完成；对应 P0 仍需通过正式事务和回归测试。

实施状态说明：以上是 Batch 0A 的历史过渡策略。Batch 4/4B 已用原版风险等价路径取代 Charge/liquid 固定封锁；Batch 5 又把 observation 完全移出 display lifecycle，因此 important-target 新 note 的固定封锁也已解除。它仍默认关闭，只写带 Qud Autopilot secret ID/text prefix 的原版 map note并保留清理入口。当前这些结论均未完成 gameplay 验证。

### P0-01 发布模板包含已启用的个人规则

证据：

- `Config/rules/autoget.json` 包含 Scrap Metal、Chem Cell、Scrap Electronics、Laser Pistol、ScrapX 等启用规则。
- `Config/rules/disassemble.json` 包含 Scrap Metal、Desert Rifle、Scrap Electronics 等启用规则。
- `Config/rules/sell.json` 包含 Steel Arrow、Lead Slug 等启用规则。
- README 把这些受跟踪文件描述为默认规则模板。

风险：

- fresh install 会继承个人偏好甚至测试项；
- 默认 autoget hook 开启时会立即改变游戏行为；
- 直接清空文件又可能删除当前用户真正需要的规则。

拟议修复：

1. 在任何清理前，对现有文件做来源分类并生成迁移报告。
2. 受跟踪模板只保留空规则或明确禁用的示例。
3. 可变规则迁移到 `DataManager.LocalPath(...)` 下的 Qud Autopilot 专用目录。
4. 首次迁移必须可重复执行；已迁移时不得重复覆盖。
5. 若目标目录不可写或 JSON 无法验证，停止迁移并保留原文件。

来源分类至少包含：

- 与某个已知发布提交 blob/hash 完全一致的 packaged template；
- 相对发布模板发生本地修改的文件；
- 带 `ui_*` ID、时间戳或其他生成痕迹的规则；
- 无法可靠判断来源的 ambiguous 文件。

任何类别都先完整备份。ambiguous 文件不自动丢弃，也不直接作为启用规则迁入；迁移报告列出差异并等待用户确认。不能仅凭“文件存在”认定它是用户规则，也不能仅凭“与已知污染模板一致”认定用户不需要其中内容。

验收：

- 从全新安装启动时没有任何启用的自动拾取、拆解、买卖规则。
- 现有规则迁移前后逐项一致，原文件有备份或明确保持未动。
- 模拟 Workshop 更新后，用户规则不被模板覆盖。
- 坏 JSON 不会被空默认配置静默取代。

### P0-02 Autoget 覆盖原版 capability veto

证据：

- `AutopilotAutoget.cs` 同时 patch `ShouldAutoget` 和 `CanAutoget`。
- `CanAutoget` postfix 可以把原版 `false` 改成 `true`。
- 本体 `CanAutoget` 还检查真实/临时对象、相位、隐藏、可拿取、`NoAutoget`、玩家丢弃物等条件；本 mod 的替代检查没有完整覆盖。

风险：

- 自动拿取原版明确不允许 autoget 的对象；
- 覆盖其他 mod 的安全 veto；
- 随游戏版本更新产生新的漏检条件。

拟议修复：

- 删除或永久禁用翻转 `CanAutoget=false` 的逻辑。
- 规则只影响偏好层 `ShouldAutoget`。
- Qud Autopilot 的 allow 规则只能在原版 capability 已允许后生效。
- deny 规则仍可以把结果收紧为 false。
- `PickupPlayerDropped` 不再影响 vanilla autoget hook。若保留该能力，只能用于玩家主动打开的 Nearby/Zone Pickup 预览与确认路径，并在 UI 中明确标出玩家丢弃物。

验收：

- hidden、异相、`NoAutoget`、玩家刚丢弃、不可拿取对象均不被自动拾取。
- 另一个测试 patch 返回 `CanAutoget=false` 时，本 mod 不覆盖它。
- 普通允许对象仍能按 allow/deny 规则工作。
- 手动批量拾取是否允许选择玩家丢弃物与 autoget veto 分开测试，不共用同一个布尔含义。

### P0-03 自动换电池绕过原版事务

证据：

- 审计起点的 `AutopilotCharge.ExecuteReplacement` 直接执行 `SetCell(null)`、移动对象和重新 `SetCell(...)`；Batch 4 已删除这条路径。
- 本体提供 `EnergyCellSocket.AttemptReplaceCell(...)`，包含事件、损坏/EMP、上下文、能量、声音和失败处理。
- 审计起点实现先拆旧 cell，后续任一步异常都可能留下部分完成状态。
- 审计起点候选去重按对象引用处理，堆叠 cell 可能只能服务一个目标；Batch 4 预览现按 `Count` 分配容量。

风险：

- socket 留空；
- cell 脱离正确 inventory/context；
- 绕过其他 part 或 mod 监听的事件；
- 批量替换与能量消耗不一致。

已确认产品边界与修复：

- 执行层只调用一次原版 `InventoryActionEvent` / `ReplaceSocketCell` 入口，不再直接 `SetCell`、移动 cell 或额外调用 `UseEnergy`。
- 每次自动执行最多更换一个 cell；后续目标留给下一个合法动作时机。
- 预览以 stack `Count` 为容量；执行把原 stack 交给本体，由本体 `RemoveOne` 取得具体 member。
- `ObjectTarget` 快捷路径不会自行调用 `CanBeSlottedEvent`，因此 mod 在提交 action 前必须补做同一原版 veto 检查。
- 本体 `AttemptReplaceCell` 已确认可能在新 cell 移除失败时只拆下旧 cell，并仍返回/发送部分成功侧事件；按用户确认的原版风险等价策略，本 mod 不尝试手写回滚，但必须按最终 socket 状态报告并停止本次触发。
- 上游证据和建议修复单独记录在 `Docs/UpstreamEnergyCellReplacementBugReport.md`。

验收：

- 覆盖正常、堆叠 cell、损坏 socket、EMP、不同 cell 类型、物品在容器内、替换中对象失效。
- 先通过本体 IL/API 枚举当前版本真实存在的 replacement events；至少验证已确认的 `BeforeReplaceCell` 仍被触发，不预先假设一定存在 After 事件。
- 正常路径最终 socket 必须确实指向所选 replacement，才计为完成；仅原版返回 `true` 不足以计成功。
- 一次触发不会无偿完成多个本应消耗动作的更换。
- veto、false、异常或最终 socket 不符时停止，不执行第二个 replacement，也不运行 mod 手写补偿事务。
- 记录原版已知非原子边界为 known limitation；游戏内测试同时核对事件、能量和最终 socket，而不虚假声明 mod 提供了强于原版的原子性。

### P0-04 Display marker 与 journal note 递归

证据：

- `GetDisplayNameEvent` postfix 调用 important target observation。
- observation 可调用 `TryAddJournalNote`。
- note ID/正文构造再次获取 clean display name，从而重新进入同一 postfix。
- record/note 尚未写入时没有稳定终止条件。

风险：

- 启用可选 location/target notes 后发生无限递归或 StackOverflow；
- StackOverflow 不能依赖普通 `catch` 安全恢复。

修复边界：

- display postfix 只做无副作用的格式化，不写外部状态、不写 journal。
- important target observation 移到明确的可见对象扫描、zone 进入、Look 或用户主动扫描事件。
- 名称标识使用不触发 display event 的稳定 blueprint/基础名称。
- 增加 thread-local reentrancy guard 作为防御，但不把 guard 当作主要架构修复。

验收：

- 开关 notes 后连续查看同一目标不会递归、重复 note 或重复写磁盘。
- 关闭 notes 时 display marker 不产生任何外部写入。
- 清理 notes 后可重新观察并只创建一条 note。

### P0-05 CommandEvent 双重拦截与总开关不完整

证据：

- `QudAutopilot.cs` 同时 patch 非 ref overload 和 ref-bool overload。
- 本体外层 overload 会调用内部 overload。
- 对未完全消费的命令，两层 prefix 都可能执行准备逻辑。
- 命令路由和部分 Reactive Reload 路径未统一检查 `QudAutopilot_OptionEnabled`。

风险：

- autoexplore prep、扫描、配置写入或未来挖掘执行两次；
- 用户关闭总开关后仍有行为变化；
- 难以推断一次按键对应几次副作用。

拟议修复：

- 只 patch 最深层、真正决定结果的 ref overload；或在无法稳定定位时使用严格的 thread-local depth guard。
- 建立单一 `FeatureGate.CanRun(feature, actor, context)`。
- 总开关关闭时，只允许打开状态/诊断/清理/卸载准备等明确的恢复入口。
- 所有 Harmony reactive patch 在入口处检查同一 gate。

验收：

- 每个方向命令只记录一次 handler trace。
- 总开关关闭后，拾取、整理、交易选择、Reactive Reload、markers、wiki action 和 autoexplore patch 均不改变原版行为。
- 重新开启后无需读档即可恢复预期行为。

### P0-06 Pickup 动作边界与清理不完整

证据：

- nearby pickup 对九宫格对象直接调用 `TakeObject`，没有验证 LOS、阻挡或合法边。
- zone pickup 以几何相邻判断是否可拿，实际路径可能需要绕墙。
- 一个 `Continue` 可以拾取多个对象后又移动，连续消耗多个动作。
- `PlayerAvoid` 等临时状态主要在正常 Complete 时清理；中断、无路或移动失败可能遗留。
- 每次继续都会为所有剩余目标重新构造和排序完整路径，最坏接近 O(N² × pathfinding)。

风险：

- 隔墙或隔门拿物；
- 一个调度回调跨越多个回合；
- 中断后影响玩家后续寻路；
- 大区域卡顿。

拟议修复：

- 保守版本只允许同格 pickup；若支持相邻格，必须证明存在合法一步路径并通过原版拿取命令入口。
- 每个 `Continue` 最多执行一次移动或一次拿取。
- action 自己拥有的临时状态统一在 complete/cancel/error/finally 清理。
- 缓存当前目标和路径；目标失效后再选择下一目标。
- 对不可达目标建立本次 action 的 blacklist，避免反复寻路。
- 无论全部还是部分完成，拾取后 hook 最多执行一次，并传入真实完成数量。

验收：

- 覆盖同格、相邻无遮挡、隔墙、关闭的门、路径绕行、目标被其他对象拿走、路径中出现敌人。
- 每个 scheduler step 只有一个耗能动作。
- 所有退出路径后临时 avoid/path 状态恢复。
- 在 zone topology 不变、N=100、没有路径失效的固定场景中，以诊断计数验证完整 action 的 pathfinding 次数不超过 N；每次因 topology/目标失效重算都单独计数并记录原因。

### P0-07 Zone Trade 商人信号过宽

证据：

- 当前逻辑接受 `WillTrade()` 或 `Commerce` part。
- 现有日志把 Joppa 多名普通 NPC、watervine farmer 和 Six Day Stilt zealot 列为 merchant。
- 当前本体 `GameObject.IsMerchant()` 使用 `Merchant` tag/property 或 `GenericInventoryRestocker`。

风险：

- Zone Trade 展示大量非目标 NPC；
- 自动选择边界与文档承诺不一致；
- future feature 可能对普通 NPC 执行批量逻辑。

拟议修复：

- merchant 候选使用本体 `obj.IsMerchant()`。
- `[restocks]` marker 使用 `GenericInventoryRestocker`，不等价于所有愿意交易对象。
- 任何额外例外必须有明确 blueprint/API 证据和单独测试，不再使用 `WillTrade()` 兜底。

验收：

- Joppa 普通农民、普通愿意交易 NPC、同伴和玩家拥有对象不出现。
- 有 Merchant 信号的商人和带 restocker 的商人出现。
- modded merchant 正负例各至少两个。
- 测试前在 TestPlan 固定实际 blueprint/mod 版本；若当前环境没有合适 fixture，该兼容性项记录为 pending，不用临时创建会进入正式存档的自定义测试对象。

### P0-08 Autoexplore hostile patch 作用域过宽

证据：

- postfix patch `ExtraHostilePerceptionEvent.Check`，通过清空 `Hostile` 忽略远处敌人。
- 当前本体调用方额外检查 null，所以当前版本通常不会因返回值仍为 true 而崩溃。
- 同一 hostile 检查还被 ActionManager、butcher、harvest 和其他持续动作使用，并非 autoexplore 专属。

风险：

- 非探索动作也可能忽略本应中断它们的敌人；
- `Hostile=null` 与返回值 true 的 API 契约不一致，对未来版本或其他 mod 脆弱。

拟议修复：

- 仅在 `AutoAct.IsAnyExploration()` 启用：包括 autoexplore 及其嵌套 vanilla autoget，不包括独立 autoget、butcher 或 harvest；实际 AutoAct 矩阵仍需游戏内验证。
- 忽略敌人时同时设置 `ref __result=false`。
- 将“远处且未追击”的判定封装为无副作用函数并单独测试 range 边界。

验收：

- autoexplore 可按设计忽略范围外且未追击的敌人。
- butcher、harvest、普通等待和其他 AutoAct 不受影响。
- 敌人进入范围、开始追击或在探索中途出现时立即停止。

### P0-09 Rule loader 可能把无约束规则解释为匹配全部

证据：

- 缺失 `action` 时，当前 action 比较可以被跳过。
- `match:null` 或所有谓词为空时，`Matches` 中没有失败条件，可能返回 true。
- schema version、未知字段、tier/range 边界没有统一验证。
- Rule Editor 若目标 blueprint 为空，可能生成不具有效约束的规则。

风险：

- 一个手写错误、旧版本规则或 UI 边界值可能选择全部可见对象；
- 对 disassemble、sell、buy、unload、charge 或 liquid 动作而言，这是破坏性 fail open；
- preview 正常但配置在执行前重载时，候选集合可能发生不可预期的扩大。

拟议修复：

- 文件级 schema version 必须属于受支持范围。
- 每条 enabled rule 必须具有 ID、精确 action 和至少一个有效约束。
- 不支持或越界字段使该规则无效，并提供包含 rule ID 的诊断。
- 整个配置无法解析时，对应破坏性模块停止执行；可使用明确标记的 last-known-good，但不得静默使用宽松默认值。
- preview 和 run 使用同一个已经验证的 immutable rules snapshot；执行时只重新验证对象状态，不在中途切换规则版本。

验收：

- 覆盖空 match、null match、缺 action、未知 action、缺 ID、旧 schema、未知字段、越界 tier/range 和坏 JSON。
- 任一无效规则都不能增加候选；错误信息能定位文件和 rule ID。
- 配置在 preview 后发生变化时，本次 run 要么继续使用原 snapshot，要么要求重新 preview，不静默扩大选择。

### P0-10 液体事务异常路径可能不守恒

证据：

- 审计起点的液体移动通常先 `Split(amount)`，再对目标执行 `MixWith(...)`。
- 审计起点在 split 成功后若 mix 或后续上下文操作抛出异常，回滚是 best effort，并会吞掉部分恢复异常。
- 审计起点没有统一验证源和目标在失败前后的总 volume/composition 守恒；Batch 4 当时加入 snapshot、postcondition、rollback 与 process lock，后由 4B-2 改为必要结果观察和 partial 报告。

风险：

- 异常路径可能丢失液体、留下额外对象或改变混合组成；
- 自动 Tidy 可能连续处理后续目标，扩大一次失败的影响。

Batch 0A 历史策略与 Batch 4 当前实施：

- Batch 0A 在完整事务落地前执行第 5.1 节的安全封锁；Batch 4 已取代固定封锁。
- 本体 API 调查没有找到比 `LiquidVolume.MixWith` 更完整的受控容器间 transfer 入口。
- Batch 4 曾抽出显式故障注入 adapter，并实现 snapshot、postcondition、字段恢复和 rollback-failure process lock；4B-2 已删除这些机制，它们只保留为历史审计事实。
- 2026-07-12 维护性复审确认，字段恢复无法撤销已发送的事件或第三方状态，反而可造成 observer 与最终对象状态不一致；Batch 4B 将用原版风险等价语义取代它。
- 稀有、反应型、未知和 mod-provided liquid 不属于产品范围：代码只允许 `water`、`blood`、`oil`、`honey`、`cider`、`acid` 六个常见 ID；其他 ID 不建组、不预览 transfer、不进入事务，配置中的 `other` 不能放宽该边界。
- 调用方不预先 `Split`；每笔执行只调用一次原版 `MixWith(... Amount, UseTempSplit:false)`，并在 veto 后、Mix 前再次重验证。

修订后验收（Batch 4B）：

- 只接受 `water`、`blood`、`oil`、`honey`、`cider`、`acid` 六种 common pure liquid；其他 ID 不建组、不估价、不进入事务。
- 调用方不预先 `Split`；每笔只调用一次原版 `MixWith(... Amount, UseTempSplit:false)`。
- 正常成功校验源/目标 volume 和 composition；false、异常或简单守恒失败标记 `possible-partial` 并立即停批，不恢复内部字段、不手写逆事务、不进程锁死。
- 自动整理关闭时，pickup 和 autoexplore prep 不触发任何液体变更。

### P0-11 发布 liquids 模板指纹漂移封锁 fresh install

审计时静态证据：

- `AutopilotConfigMigration.BuildCandidates()` 硬编码 `Config/rules/liquids.json` 的旧 SHA-256 `ed4b9f9a...3ae2929`。
- 当前发布文件 SHA-256 为 `bfb8b499...663f61`。
- 无 completion marker 时，当前模板进入 `modified-or-ambiguous-user-file` 和 approval 路径；全局 preflight 因此不初始化任何默认配置。
- 现有本机已有 completion marker，所以不能用当前 Local 启动状态否定该缺陷。

风险：空 Local 的新安装可能被要求对官方模板做人工 hash approval，且整个 mod 配置初始化被封锁。

验收：在复制的测试目录覆盖空 Local、无/损坏 marker、有效 Local target、当前 packaged template 和用户修改 legacy 文件；不覆盖或删除用户字节。

实施结果：liquids 官方指纹已更新为 `bfb8b499...663f61`；`Tools/Batch4B0Harness` 在临时复制目录中对空 Local、三类无效 marker、有效 Local target、修改/损坏 legacy、stale fingerprint 拒绝与幂等重跑通过 50/50。真实游戏启动仍为 `not verified`。

## 6. P1 正确性与产品边界

### P1-01 设置、Options 和菜单统一

已确认问题：

- 代码引用大量不存在于 `XML/Options.xml` 的 option ID；
- 缺失 option 使用 fallback，部分模块因此永远无法由玩家关闭；
- `AutoDisassembleAfterPickup` 默认 No，但没有可操作的 UI 入口；
- 菜单提示“module switches 在 Options”，实际并不存在。

拟议方案：

- Options 只保留 mod 总开关、日志/debug、兼容性等全局设置。
- 自动化行为统一由外部 automation settings 和主菜单管理。
- 引入一次性 legacy option migration，之后不再读取不可见 option。
- 菜单显示“当前生效来源”，避免 Options 与 JSON 互相覆盖。

### P1-02 Local Wiki 的鉴定/剧透边界

已确认问题：

- 未理解 artifact 也能获得 Local XML action。
- 面板使用 `AsIfKnown=true` 名称，并显示精确 blueprint、tags、properties、parts 和 XML。
- handler 没有再次验证总开关、本地 wiki 开关和已有 action result。

已确认方案：

- 保留 Local Wiki 总开关。
- 新增面向玩家的“对未鉴定物品开放完整 Local Wiki/XML”子开关，默认关闭。
- 子开关关闭时，只对 `Understood()` 的物品显示完整面板；未理解物品不泄露 blueprint、parts 或 XML。
- 子开关开启时允许完整显示，但 UI 明确标注这是 spoiler 行为。
- 在构建 context action、执行 handler 和最终渲染三处都重新检查总开关与子开关，不能只隐藏菜单入口。
- 只读 popup 不主动 `RequestInterfaceExit`，返回 inventory/context 的行为需要实测。

实施结果：

- Batch 6 建立共享 disclosure snapshot。Local Wiki 总开关和默认关闭的 spoiler toggle 在 action creation、handler 和 final renderer 三层独立重验；伪造 command 或 direct panel 不能绕过最后一层。
- Toggle 关闭时，Structured Preview 的列表、搜索、详情、报告/日志与已鉴定 root 引用的未鉴定 ammo/cell/reflected object 都独立脱敏，不请求 `AsIfKnown=true`/blueprint/parts/XML。Toggle 开启时 root 与 nested object 明确标记 `[SPOILER]`。
- 自定义 inventory command 在原版 handler 前消费，不再新写 inventory-action bookkeeping 属性。Batch 6 隔离/源码边界 harness 66/66；真实 modern/classic UI 返回和其他 Wiki mod 共存仍 `not verified`。

### P1-03 Mass Psychometry 必须经过原版激活门槛

已确认问题：

- 批量 Run 直接学习 blueprint/recipe，没有调用原版 `Psychometry.Activate(item)`。
- 因此绕过 confused、activated ability 可用性/cooldown，以及 Reality Distortion 检查。
- prompt 数量可能包含太复杂、已知或无法生成 recipe 的对象。

已确认方案：

- 只拦截玩家主动触发 Psychometry 的原版 ability command；删除 Qud Autopilot 独立 Preview/Run 旁路。
- 先预飞真实可学习候选 `N`，再让玩家首次确认。取消时不调用 Activate，不修改 recipe 状态。
- 首次确认后，对首个实际候选恰执行一次原版 `Psychometry.Activate`；失败则整批终止。
- Activate 后从 live inventory 重新规划。只在候选 identity/key 集合发生变化时才用新 `N` 二次确认；正常未变化路径只有一次 prompt。
- 每个 recipe 写入前重新验证，并处理 sample/recipe 缺失；只提交原版 learned blueprint / known recipe 状态。
- 保留 actor/player/owner check 和批次 reentrancy guard。Sundries 共存采用明确 Harmony 优先级：本功能开启时由 Qud Autopilot 优先领取精确 command，关闭时 fail-open 让 Sundries/原版继续处理。

实施结果：Batch 6 已按上述顺序实现，隔离/源码边界 harness 66/66。候选语义覆盖 visible direct inventory、actor-specific vanilla action、epistemic status 2、Sifrah/复杂度、exact `ActiveBlueprint ?? Blueprint` 和 exact learned/known recipe；候选集合比较不受背包枚举顺序影响。真实 ability/cooldown/confused、Reality Distortion、Sundries 共存、recipe 存档/卸载仍 `not verified`。

### P1-04 Importance marker 使用本体可靠信号

已确认问题：

- trainer 通过猜测 SkillTrainer/Trainer/Teaches 等 tag/property，Base XML 中没有可靠对应。
- 原版 Water Ritual 学技能实际通过对象属性、`WaterRitual/SellSkill` xTag 和 faction skill 链路解析。
- `WaterRitualLiquid` 是液体偏好，不是可进行水仪式的充分条件，会给大量继承对象误标。
- `[quest]` 主要依赖静态 QuestGiver，不能代表当前活跃任务关系。

拟议方案：

- `[restocks]`：只认 `GenericInventoryRestocker`。
- `[merchant]`：只认本体 `IsMerchant()`。
- `[trainer]`：复用本体 Water Ritual skill resolution 链路；解析不到则不标。
- `[ritual]`：以真实 Water Ritual eligibility/GivesRep 等信号为准，不使用 `WaterRitualLiquid` 兜底。
- `[quest]`：只在对象与当前已接任务存在可靠直接关系时显示；没有可靠信号则不猜测。
- `[quest-giver]`：单独表示静态可能提供任务的对象，不冒充当前任务目标。
- 每次 display 请求只读取一次 settings snapshot，不重复访问磁盘。

### P1-05 Footprint audit 与卸载文档收紧

已确认问题：

- 当前 audit 只扫描 game systems、玩家、直接 inventory/equipment 和当前 zone。
- 没有扫描 unloaded zones、嵌套容器、journal、recipes、activated abilities 或 object blueprint。
- 旧自动挖掘留下的原版 Dig ability 不包含 QudAutopilot 字符串，当前 audit 无法发现。
- Milestones/Uninstall 的完成措辞强于 test matrix；另一方面，现有 Player.log 确有一次 mod disabled 后加载和保存成功的运行迹象。

拟议方案：

- 文档将其改名/描述为“有限 loaded-scope footprint scan”。
- 能安全扩展的部分加入 blueprint、递归玩家 inventory 和 Qud Autopilot journal 前缀。
- 明确列出永远无法由该扫描证明的范围。
- 正式卸载验收继续依赖禁用/物理删除后的加载、行动、保存和回访旧 zone。
- 测试记录同时保存游戏版本、mod commit、其他 mod 列表和测试存档类型。

### P1-06 Protected Storage 退役策略

已确认问题：

- 产品决定是暂缓/不做，但字段、状态文件、容器 hook 和部分调用仍存在。
- 菜单没有关闭旧 true 状态的入口。

拟议方案：

- 迁移时强制将旧 setting 设为 false。
- 停止新建 `protected_storage.json`，移除活跃运行时 hook。
- 保留一个只读迁移/清理路径，直到确认没有旧状态需要处理。
- 不删除 `QudAutopilot_CommandListener` 的 ObjectLoaded 自删除兼容壳；旧存档仍可能依赖它清除遗留 part。

### P1-07 配置迁移全局封锁与写入成功语义

审计时已确认问题：

- 多文件迁移仍可在文件之间中断，但一个 invalid/ambiguous/conflict 会封锁所有 target 和默认初始化。
- completion marker 丢失或损坏时，即使 Local targets 各自有效，全局迁移也可能把它们当作 conflict 并封锁 mod。
- `TryWriteValidatedJson()` 可能在 primary 已成功 replace 后因 LKG 写入失败返回 false，使报告状态与真实文件状态不一致。

实施进度：Batch 4B-0 已将 primary 和 LKG 分开报告；primary 成功后立即设置 `written=true`，LKG 失败只记录 best-effort warning。Batch 4B-3 已实现有效 Local target 权威、无效 Local 原字节保留且只封锁对应文件、逐 candidate 独立备份/迁移、无 global preflight/stop-after-first，以及 completion marker 仅诊断。v1 证据保持只读，新迁移证据使用 v2 namespace；隔离 harness 72/72。

## 7. P2 性能与维护性重构

### P2-01 配置仓库的缓存与可观测性优化

最小可用的统一配置仓库属于 Batch 1 的正确性基础设施，不等到 P2 才建立。本节只描述在验证、迁移和原子写入已经正确以后追加的缓存与可观测性优化。

目标结构：

```text
AutopilotConfigRepository
├── immutable packaged defaults
├── validated user rules snapshot
├── validated automation settings snapshot
├── last-known-good snapshot
└── atomic writer + migration report
```

要求：

- 按完整路径、schema kind 和可观测文件 generation 缓存；
- 一次 action 使用同一个 snapshot，编辑在深拷贝上进行；
- 保存继续验证来源 SHA；reload 成功后再整体替换私有发布代；
- 日志只记录实际 reload 或错误，不记录每次 cache hit；
- JSON model 的计算属性使用 `JsonIgnore`，不写回无意义字段。

Batch 4B-1 实施结果：稳定有效或无效的 settings/repository/readiness generation 均复用缓存；`ValidEmpty` 已删除；同长度且同 mtime 的外部编辑必须通过显式 reload/失效发现。临时路径、stat、读取或 validator 故障不会永久负缓存。该句记录 4B-1 当时的缓存边界；4B-3 后续已独立完成 per-file migration，并删除 Legacy Options runtime readiness gate。

需要迁出 mod 安装目录的可变文件不只包括 pickup/sell 等规则，还包括：

- 全部 `Config/rules/*.json`，包括 charge、liquids、unload 和当前未使用/预留文件；
- `automation_settings.json`、profile 和所有会改变执行行为的 state；
- `important_targets` 等需要按存档隔离的外部状态；Tidy pending 只保存在进程内，不持久化；
- test matrix、运行日志和诊断输出等本地开发产物。

`protected_storage` 按退役策略处理；无消费者的 `combat.json` 不迁移成活跃配置。每类文件都必须定义 malformed/unsupported 时的行为。特别是 automation settings、profile 和 liquids 配置不能在解析失败后静默回到更宽松默认值并继续破坏性动作。

### P2-02 SafetyContext 集中计算

审计时多个模块各自扫描安全范围，并可能在同一次动作内重复扫描。

4B-1 实施结构：

```text
AutomationRequest
├── actor / feature / source
├── settings snapshot
├── rules snapshot
├── SafetyContext
└── cancellation / action budget
```

同一 request 只进行一次危险扫描。SafetyContext 必须明确当前只保证什么，例如可见 Brain hostile 和距离范围；未检查的环境危险、状态效果或其他行动不得在 UI 中暗示为已覆盖。

Batch 4B-1 实施结果：同步 Charge/Auto Charge、Unload、Safe Stack、Liquids/Tidy 和 Disassemble 顶层请求显式捕获并向内传递同一 `AutopilotSafetyContext`；Autoget/Pickup 以及 advisor/simulation 的规则决策也固定同代 settings/rules。对象、holder、topology、阈值和原版 action 必需条件仍在提交前实时重验；OngoingAction 在真实 `Continue()`/turn 边界建立新 request，而不是跨回合复用旧 hostile 结论。

### P2-03 Autocharge 触发节流

审计时 `PlayerTurn` 高频触发会重复：读取 settings、解析 charge 规则、读取 profile、扫描安全范围和写 Info 日志。4B-1 已收敛同一同步 request 的 settings/rules/SafetyContext 与 hostile scan；inventory/equipment dirty flag 或游戏 tick 节流尚未实施。

拟议顺序：

1. 快速检查玩家是否存在可能需要处理的 socket；
2. 检查 feature gate 和 cooldown/dirty flag；
3. 获取一次 settings/rules snapshot；
4. 获取一次 SafetyContext；
5. 最多执行一个原版事务。

优先考虑 inventory/equipment 变化驱动；若本体事件不稳定，使用明确的游戏 tick 节流，而不是每回合全量扫描。

### P2-04 Zone pickup 路径规划

采用“当前目标 + 当前路径 + 不可达集合”，不在每个 step 对所有剩余对象全量 pathfind 和排序。目标选择可以先用廉价距离排序，再只为少量候选求真实路径。

### P2-05 外部状态按存档隔离

`important_targets` 等会跨读档影响后续行为的状态，建议保存到：

```text
QudAutopilot/state/<GameID>/...
```

要求：

- 只读取原版 `The.Game.GameID`，不向存档写自定义 ID；
- 无 GameID、主菜单或新游戏初始化阶段不得误用上一个存档状态；
- 为旧的全局状态提供一次性、保守迁移；无法确认归属的记录不自动分配给任意存档。

### P2-06 原版事务包装瘦身

- 每个顶层 request 只读取一次 settings/rules/safety snapshot；对象前重验只保留有效性、持有关系、当前阈值和原版 action 必需条件。
- Charge 删除会误报第三方正常 handler 的过度精确 blueprint/charge/identity postcondition，保留最小 socket 结果检查。
- Safe Stack 删除多轮 O(n²) grouping/目标扫描，保留每次原版 `CheckStack()` 后的守恒异常停批。
- Unload 删除不可回滚的精确 blueprint/unit 基线，逐项调用原版 ammo/cell 事务。
- Batch 4A 保留其逐项部分提交核心；preview 可直接接受原版确定性 `RepairCost/RustedRepairCost` cache，不复制原版生成算法。

实施结果：Batch 4B-2 已完成上述 Charge、Safe Stack、Unload 与 liquid wrapper 前向瘦身；生产事务代码净减少约 700 行。Charge 33/33、Liquid/Tidy 37/37、Safe Stack/Unload 34/34，真实 gameplay 仍待永久矩阵。

## 8. 功能专项方案

### 8.1 原版 message log 降噪

审计起点问题：

- `DeduplicateLogMessages` 的文案只描述外部日志去重，但实际还切换原版 `Player.Messages.Terse`。
- 同一开关默认开启。
- `LiquidVolume.ProcessContact` 在当前本体并不通过 Terse 控制 swim/wade 文本，因此现有 patch 无效。
- prefix/postfix 没有 Harmony finalizer；异常时全局 Terse 状态可能无法恢复。

已确认方案：

- 外部日志去重和 vanilla message filtering 完全拆开。
- vanilla filtering 使用独立、默认关闭的选项。
- 删除无效的 liquid Terse patch。
- 针对 watervine、blocked path 的实际消息生产点或消息 ID 做精确 patch。
- 不对 MessageQueue 做宽泛 substring 全局过滤。
- 若必须临时改变全局状态，使用 depth counter + finalizer 确保异常恢复。

实施结果：

- Batch 7 删除了全局 `Player.Messages.Terse` 切换、旧 `Physics.EnterCell` wrapper 和对当前本体无效的 `LiquidVolume.ProcessContact` patch。外部 Qud Autopilot log dedup 保留自己的开关与状态，不再联动 vanilla message filtering。
- 新增两个独立、默认关闭 Options。Watervine 路径只 Postfix 原版 `Physics.SkipInPassingBy(GameObject)`，且只对 blueprint ordinal exact `Watervine`、无 runtime `SeenMessage`、`IsImportant()==false`、无 `Brain` 的 routine object 返回 skip；原版已 skip 不被翻转，Gnawed/Chiliad/Bloody、QuestItem/Storied/玩家 mark 和 creature 等保留，异常 fail-open。
- Blocked-path 路径只在 `Physics.HandleEvent(ObjectEnteringCellEvent)` 中查找唯一 exact “The way is blocked by ” string anchor，并验证后续 opcode 为 `call`/`callvirt` 且 method 是同签名 `AddPlayerMessage`，然后只替换 call operand。锚点不存在、多义、opcode 或 call 形状不匹配时返回完整原 IL 并 fail-open；thread-static blocker/mover 上下文由 Harmony finalizer 在正常和异常退出时恢复。
- 窗口键是同 GameID、zone ID、player 引用、blocker 引用和 exact text。第一行显示；距离最后一条实际显示行 `<=3` turns 的同键重复被折叠，被折叠尝试不刷新窗口。不同对象即使文字相同也不折叠；缺 GameID/zone/turn、非玩家、碰撞、world-map/战斗/危险与其他文本均保留原版。最后 blocker/mover 在 process-only cache 中以 `WeakReference` 保存，不强留旧存档对象。
- External logger 的 exact duplicate 热路径在 timestamp formatting、复合 key/临时 `List`、Recent/file/Unity 写入前返回；下一不同行才以相同顺序 flush summary。Thread reentrancy 使用 `[ThreadStatic]` guard，共享状态在同一 `Gate` 内串行；Warn/Error/exception/force/多行/过长行不折叠。
- `Tools/Batch7Harness` 56/56，全 Scripts C# 9 warnings-as-errors 编译通过。游戏未启动；真实 UI/gameplay、Workshop `3395456880` 共存和长时性能仍 `not verified`。该 Workshop 自己的全局 pass-by 选项默认开启，测试 Qud Autopilot 精确 Watervine 路径时必须先关闭它。

验收：

- 开关关闭时与 vanilla 完全一致。
- 只抑制目标重复消息，不抑制战斗、伤害、敌人、状态、任务和交易信息。
- 相同消息跨时间窗口、不同对象和不同上下文的边界明确。
- 使用测试专用 fault hook 让被包裹的消息生产调用抛异常，验证 Harmony finalizer/depth guard 会恢复原版日志状态；fault hook 不进入发布运行路径。

### 8.2 Tidy Pack 自动触发

审计起点实现每个 nearby/zone pickup 批次结束都可能立即运行 Liquids + Safe Stack；autoexplore prep 也会间接触发 pickup，因此频率过高。Batch 8 已完成前向替换：pickup-finalization Tidy 调用和 `IsAutoTidyAfterPickup` 运行时符号已删除，只实施已确认的 zone/rest 调度；v1 raw 字段仅为严格迁移保留。

已确认交互：

- 永久保留 `Run Tidy Pack once` 手动按钮。
- 增加一个“换区或休息后自动整理”开关，同时控制两种自动触发，默认关闭。
- 手动按钮不受自动开关影响。
- 废弃 `AutoTidyAfterPickup`；旧值不自动启用新开关。
- 不使用每天一次或固定 tick cooldown。

Zone change 语义：

- 以 `ZoneManager.SetActiveZone(Zone)` 完成后的真实 old/new playable ZoneID 变化为信号。
- 初次读档、同 zone 重新激活和 world map 本身不触发；world map 进入本地区域可以触发。
- zone postfix 只创建进程内 pending，不在 `SetActiveZone` 调用栈中修改 inventory。

Rest 语义：

- 包含 `Rest until healed`、`Rest until party is healed`、`Rest until morning`，对应 AutoAct `r`、`r+`、`z` 会话。
- 不包含单回合 Wait、Wait 20/100/N、Make Camp。
- 会话必须至少经过一个游戏回合；自然完成或玩家手动取消均视为“休息后”。
- 敌对事件打断时，SafetyGuard 单次跳过并清除 pending，不在战斗后补跑。

调度与安全：

- zone/rest hook 只排队；下一次 player-turn boundary 先消费 pending。只当玩家处于 playable zone 且 AutoAct 空闲时才最多尝试一次；如果该边界 AutoAct 忙，当次直接跳过且不延迟补跑。
- 同一边界内的多个 reason 合并为一次。
- preflight 无变化、配置无效或上下文不安全时清除本次 pending，不持续重试。
- pending 是进程内临时状态，不写入存档或外部 cooldown 文件。
- 手动和 zone/rest 自动入口均复用修订后 Batch 4B 事务。任何 false/异常/后置不符都已在调用前清除 pending，标记 `possible-partial` 并停止本次 liquid 批次，不在战斗后或下一边界补跑。

实施证据：`Tools/Batch8Harness` 59/59，全 Scripts 使用当前游戏 Managed 引用手动 C# 9 warnings-as-errors 编译通过，全部旧 harness 回归通过。后来完成过一次 zone-triggered Tidy smoke，但真实 Harmony 调用顺序、完整 zone/rest/伤害中断、busy AutoAct 和 inventory 结果仍 `not verified`。

验收：

- 开关关闭时，任何换区或休息都不自动整理，手动按钮仍可用。
- 覆盖本地换区、上下楼、传送、world map 往返、读档、同 zone 重激活和 zone/rest 同时 pending。
- 覆盖三种 Rest、手动取消、敌对打断和普通 Wait；每个逻辑事件最多执行一次。
- 自动执行的正常成功必须满足 P0-10 的必要 volume/composition 守恒；false/异常/后置不符只承诺 partial 报告和首错停批，不伪造强原子恢复。Safe Stack 的守恒停批另由对应永久测试约束。

### 8.3 Auto-dig

本体 API 调查结论：

- `DiggingTool.EquippedEvent` 本身会给装备者 `RequirePart<Digging>`，因此不能被直接调用来模拟临时装备；通过完整原版 `AutoEquip` 建立真实装备关系时，这属于可保留的 vanilla 状态。
- 原版装备工具后，手动移动撞墙会进入 `GameObject.Move -> Combat.AttackObject -> BeginAttack -> PerformMeleeAttack`，由原版消耗 `Combat Melee` 能量；`AttackDirection -> AttackCell` 是 AutoAct 的另一条路径。
- `Drill` 在武器事件内执行 readiness、损坏、EMP、电池消耗、HitsRequired 和 penetration 逻辑。
- 当前没有公开的一站式 API 能让背包内 Drill 直接进入这条完整链路。
- 原版存在 `EquipObject`/`AutoEquip` 事务，可安全留下合法的 vanilla 装备状态。

实施结论：

1. 稳定回退已经实现。旧 `CommandEvent` 路由不能提供可靠 Move/target 上下文，已移除；当前对 `XRLCore.PlayerTurn` 做 exact IL 基线检查。当前 DLL 必须有 12 个同签名 `GameObject.Move` call，只包装前 10 个直接玩家移动，最后 2 个 `CmdAttackNearest` call 保持原版；数量/签名/反射/异常漂移时整组 fail-open。
2. 玩家第一次手动 bump 相邻可挖墙时，若合适工具在 direct inventory 中但未装备，只调用原版 `AutoEquip(Forced:false, ForceHeld:true, Silent:false)`；无论 true/false/异常或之后的提示/日志异常，本次 Move 都截断。成功由原版 Equip Item 动作计费并提示再次 bump；下一次 bump 再完全走原版挖掘链。不会自动换回原武器。
3. 非持久 contextual attack spike 已完成调查并判定失败：当前没有方法在不改对象结构/装备关系的前提下指定 unequipped 背包工具，同时完整保留原版攻击武器选择、BeginAttack/Combat/Drill readiness/能量/事件链。该优化保持默认关闭且生产路径不可达，不实现 thread-static token。

产品边界：

- 只响应默认参数形状的玩家手动水平 bump，不加入 AutoMove、Confused movement、AutoAct、autoexplore 或 `CmdAttackNearest` 自动挖掘。
- 目标格存在 creature/door 时不触发；必须有对玩家 `IsWall` + `IsDiggable` + solid 的对象。工具只从 direct inventory 选择，必须 valid、非 hidden、已理解，同时有原版 `MeleeWeapon`/`DiggingTool`/`Drill`，并通过 `Drill.IsReady(UseCharge:false, IgnoreSubject:true)`。
- 第一次 bump 不调用 `OkayToDamage`；敌对/财产许可只在第二次 vanilla 攻击链检查一次。AutoEquip 开始后的任何结果都不落回同一次 Move，也不做退款式回滚或重试。
- 不接受 Add/Require Digging part、ability/effect、PathAsBurrower patch、手写 TakeDamage/Drill 公式、临时修改 Drill 字段，或同一回调 equip + attack + restore。

实施证据：`Tools/Batch8AHarness` 53/53，全 Scripts 对当前游戏程序集编译通过。后来的真实 smoke session 未覆盖 Auto-dig，因此真实装备槽、不可卸/诅咒装备、动作能量、墙/Drill/EMP/电池、敌对后果、其他 mod 和卸载仍 `not verified`。

### 8.4 液体整理事务

液体事务已经提升为 P0-10；Batch 4 已完成受限 common-liquid 实现和静态验收，完整证据、rollback-failed 边界与 gameplay 待测项见第 5、9、10 节及 `Docs/ValidationResults.zh-CN.md`。它不再作为普通 polish 延后处理。

### 8.5 Carry limit

当前重量 API 抛异常或最大承重无法读取时，`CanAddWeight` 返回允许，属于 fail open。

拟议方案：

- 自动拾取和自动购买在无法可靠取得重量时拒绝执行并显示原因。
- 计划累计重量使用 `long` 或经过检查的算术。
- 如确实需要不安全模式，必须由用户显式开启，不能作为异常 fallback。

## 9. 测试策略

### 9.1 测试层级

#### A. 静态检查

- 搜索自定义 `AddPart`、`RequirePart`、`AddEffect`、`AddActivatedAbility`、game system 注册和 custom blueprint 引用。
- 检查所有 Harmony patch 是否有明确作用域和总开关 gate。
- 检查所有配置写入是否位于允许的外部目录并采用原子写入。
- 编译当前游戏版本引用，记录 warning 和 patch target 解析结果。

#### B. 纯逻辑自动测试

优先把以下逻辑抽成不依赖 UI/zone 的纯函数：

- rule schema、AND/OR、action/profile、deny 优先级；
- merchant/trainer/marker 信号分类；
- Tidy zone/rest pending、合并、取消和单次消费状态机；
- candidate ordering 和 action budget；
- message dedup 时间窗口。

#### C. 游戏内 disposable save 测试

- 仅在用户确认后启动游戏。
- 先确认当前没有运行中的游戏进程。
- 使用专用测试存档，不先在主存档验证破坏性路径。
- 第一轮关闭其他 mod 建立 vanilla baseline；第二轮再加入代表性兼容 mod。
- 每次记录游戏 build、mod commit、配置 snapshot 和测试对象 blueprint。

#### D. 卸载测试

至少维护三类测试存档：

1. 只使用默认设置；
2. 曾启用两种 journal notes，并执行清理；
3. 含旧 `QudAutopilot_CommandListener` 或旧 Auto-dig 历史风险的迁移存档。

每类分别验证：

- mod 启用时保存；
- 关闭 mod 后加载、行动、换 zone、保存和再次加载；
- 物理移除 mod 后重复上述步骤；
- 回访多个曾加载的旧 zone；
- journal 中不再存在应清理的 Qud Autopilot note；
- 玩家没有新增的 Qud Autopilot 自定义结构，也没有旧方案意外增加的 Dig ability。

### 9.2 P0 永久回归矩阵

| 测试 ID | 覆盖内容 |
|---|---|
| `fresh_install_defaults` | 空 Local/无 marker 时当前 packaged template 不被误判 ambiguous，且没有启用的个人规则 |
| `config_migration_preserves_user_data` | 当前模板、用户修改 legacy、有效 Local target 与无/损坏 marker 的逐文件备份、幂等迁移和不覆盖 |
| `master_switch_off` | 总开关关闭后所有 gameplay patch 与 vanilla 一致 |
| `command_single_dispatch` | 一次命令只进入一次 handler |
| `autoget_vanilla_veto` | hidden、phase、NoAutoget、player-dropped、其他 mod veto |
| `pickup_topology` | 同格、合法相邻、隔墙、门、绕路与中断 |
| `charge_transaction` | 正常、堆叠、损坏、EMP、veto、最终 socket、一次一动作和原版已知非原子边界 |
| `safe_stack_transaction` | 原版 `CheckStack`、stack veto、逐次单位台账、异常/不守恒检测后首错停批与多组连续合并 |
| `unload_transaction` | ammo 完整 action、cell remove 子事务、能量/后置核验与外层事件缺口 |
| `journal_display_reentrancy` | note 开关、重复查看、清理和重建 |
| `zone_trade_merchant_signal` | vanilla/modded merchant 正负例 |
| `hostile_scope` | exploration 与 butcher/harvest/其他 AutoAct 隔离 |
| `invalid_config_fail_closed` | 空 match、缺 action、坏 JSON、旧 schema、未知字段 |
| `invalid_settings_profile_liquids` | settings/profile/liquids 损坏时不执行受影响的破坏性动作 |
| `liquid_transaction` | common allowlist、稀有液体硬忽略、单次原版 MixWith；成功时必要 volume/composition 守恒，false/异常/后置不符时 `possible-partial` + 首错停批，无字段级 rollback/process-lock |
| `uninstall_default` | 默认设置禁用/删除后加载保存 |
| `uninstall_notes_legacy` | notes 与 legacy listener 清理后的卸载路径 |

### 9.3 P1 永久回归矩阵

| 测试 ID | 覆盖内容 |
|---|---|
| `settings_single_source` | Options、外部 settings、legacy migration 与菜单显示一致 |
| `wiki_disclosure_boundary` | 已/未理解 root、action/handler/final renderer、Structured Preview/nested object、普通模式脱敏与 spoiler mode 的 `[SPOILER]` |
| `psychometry_activation_gate` | 预飞 N→首次确认→恰一次 Activate→重新规划→集合变化才二次确认；confused/cooldown/RD、live revalidation、recipe 缺失与 Sundries |
| `marker_signal_matrix` | merchant、restocks、trainer、ritual、quest 正负例 |
| `footprint_loaded_scope` | blueprint、递归库存、journal 前缀和明确未覆盖范围 |
| `protected_storage_retired` | 旧 true 状态被关闭、旧文件不再新建、兼容清理仍可用 |
| `tidy_event_trigger` | 手动按钮、toggle、真实换区、三种 Rest、手动取消、敌对打断和普通 Wait |
| `autodig_vanilla_fallback` | 12→前 10 call-site 边界；第一次原版装备事务只占一次动作且所有结果截断 Move，下一次 bump 走完整 vanilla Digging/Drill 链 |
| `autodig_context_spike` | 调用链调查结论为 `deferred`；默认关闭且生产执行不可达，无 contextual token/自定义 part/effect |

### 9.4 文档同步规则

每个代码批次完成时同时更新：

- `Docs/Milestones.zh-CN.md`：真实状态和下一步；
- `Docs/TestPlan.zh-CN.md`：永久回归和当次实测结果；
- `Docs/RulesAndPipelines.zh-CN.md`：配置位置、schema 和执行语义；
- `Docs/UserGuide.zh-CN.md`：用户可见行为和默认值；
- `Docs/Uninstall.zh-CN.md`：持久状态、清理范围与证据边界；
- 必要时更新 README，但不使用“完成”代替“已实现但未验证”。

## 10. 实施批次

每一批独立 review、测试和提交，不把整个重构压成一个大 commit。

### 10.1 问题、批次与验收映射

| 问题 | 实施批次 | 主要测试 ID |
|---|---|---|
| P0-01 默认规则/迁移 | Batch 1 | `fresh_install_defaults`, `config_migration_preserves_user_data` |
| P0-02 Autoget veto | Batch 3 | `autoget_vanilla_veto` |
| P0-03 电池事务 | Batch 0A 封锁；Batch 4 修复 | `charge_transaction` |
| P0-04 display/note 递归 | Batch 0A 封锁；Batch 5 修复 | `journal_display_reentrancy` |
| P0-05 命令/总开关 | Batch 2 | `master_switch_off`, `command_single_dispatch` |
| P0-06 Pickup 边界 | Batch 3 | `pickup_topology` |
| P0-07 merchant 信号 | Batch 5 | `zone_trade_merchant_signal` |
| P0-08 hostile 作用域 | Batch 2 | `hostile_scope` |
| P0-09 rule fail open | Batch 0A 封锁；Batch 1 修复 | `invalid_config_fail_closed` |
| P0-10 液体事务 | Batch 0A 封锁；Batch 4 实现；Batch 4B 原版风险等价瘦身 | `liquid_transaction` |
| P0-11 fresh-install 发布指纹 | Batch 4B-0 已实施 | `fresh_install_defaults`, `config_migration_preserves_user_data` |
| P1-01 设置来源 | Batch 2；Batch 4B-1 快照/缓存 | `settings_single_source` |
| P1-02 Local Wiki | Batch 6 | `wiki_disclosure_boundary` |
| P1-03 Psychometry | Batch 6 | `psychometry_activation_gate` |
| P1-04 markers | Batch 5 | `marker_signal_matrix` |
| P1-05 footprint/uninstall | Batch 9 | `footprint_loaded_scope`, `uninstall_*` |
| P1-06 Protected Storage | Batch 2 | `protected_storage_retired` |
| P1-07 迁移全局封锁/写入成功语义 | Batch 4B-0 / 4B-3 | `fresh_install_defaults`, `config_migration_preserves_user_data`, `settings_single_source` |
| D-01 Tidy 事件触发 | Batch 8 | `tidy_event_trigger`, `liquid_transaction` |
| D-02 Auto-dig | Batch 8A | `autodig_vanilla_fallback`, `autodig_context_spike` |
| D-07 空交易选项过滤 | Batch 4A | `trade_prompt_availability` |
| D-08 商人批量维修/充能 | Batch 4A | `bulk_vendor_services` |
| D-09 前向简化，不整体回滚 | Batch 4B | 复用 Batch 4/4A 和配置永久 ID |

### Batch 0：冻结基线与测试记录

- 更新 TestPlan 的永久回归骨架。
- 冻结 `AutopilotTestMatrix` 自动改写 Milestones 的旧逻辑。
- 记录当前游戏 build、基线 commit、现有外部文件和用户规则 hash/摘要。
- 不改变 gameplay。

完成条件：能够区分旧失败、当前未测和新回归。

### Batch 0A：临时 P0 安全封锁

- 阻止自动换电池执行手写 replacement 事务。
- 阻止 display/observation 路径自动写 important-target journal note；保留清理入口。
- 阻止自动液体整理；无法保证异常守恒时也暂时封锁手动执行。
- 拒绝 enabled 但缺少精确 action 或有效 match 的规则。
- UI 和日志明确显示 `safe-paused`，不伪装为正常成功或永久修复。

完成条件：相应危险路径不可触发，且没有删除规则、notes、cell、液体或其他用户状态。

### Batch 1：配置与默认规则安全

- 先建立最小 `AutopilotConfigRepository`：路径解析、schema validation、immutable snapshot、last-known-good、备份和原子写入。
- 覆盖 rules、automation settings、profile、liquids 等所有会改变动作选择的可变配置，不先为某一种文件重复实现临时仓库。
- 对现有文件执行 hash/blob/生成痕迹分类，输出 dry-run 迁移报告。
- ambiguous 文件等待确认；所有原文件先备份。
- 在迁移成功或获得明确确认后，清理受跟踪模板中的启用规则。
- malformed settings/profile/liquids 必须阻止受影响的破坏性动作，不能静默使用宽松默认值。

依赖：需要先确认用户规则目标目录和迁移保留策略。

### Batch 2：总开关与 patch 作用域

- 建立 FeatureGate。
- 移除 CommandEvent 双重处理。
- 修复 Reactive Reload 等遗漏 gate。
- 将 autoexplore hostile patch 限定为探索上下文。
- 暂停功能不再运行隐性扫描。
- 统一 Options、automation settings 与菜单的职责，迁移后停止读取不可见 legacy module options。
- 强制关闭旧 Protected Storage setting，停止新建状态文件并移除活跃 hook；保留必要的只读迁移/清理路径。

完成条件：`master_switch_off`、`command_single_dispatch`、`hostile_scope`、`settings_single_source`、`protected_storage_retired` 通过。

### Batch 3：拾取安全

- Autoget 不再覆盖原版 veto。
- 修复 nearby/zone pickup 拓扑、动作预算和清理。
- Carry limit 改为 fail closed。
- 优化 zone pickup target/path 生命周期。

完成条件：`autoget_vanilla_veto`、`pickup_topology` 通过。

### Batch 4：库存事务

- 状态：代码实现完成；当前游戏 Managed 引用编译 0 warning，Batch 4 IL/源码/模板断言 40/40；尚未运行 gameplay/fault-injection 矩阵。
- 自动换电池改用单次原版事务，按最终 socket 结算；不手写回滚。
- 修复堆叠 cell 容量和一次一动作语义。
- Safe Stack 使用原版 `CheckStack`；ammo unload 使用完整原版 action，cell unload 使用原版 `AttemptRemoveCell` 子事务并公开缺失的 Replace 外层事件；异常首错停批，不直接写 Count、ammo 或 socket。
- 液体仅处理 common allowlist，并使用带守恒验证和进程锁的受限原版 MixWith 事务。
- 所有执行路径在 preview 后重新验证。

历史静态完成条件：Batch 4 当时要求 Charge/Safe Stack/ammo unload 不扩大原版风险并按最终状态结算；cell unload 只承诺原版 removal 子事务语义；当时 liquid 以 snapshot/rollback/process-lock 处理失败。这些 40/40 静态断言仍是历史证据；当前实现已由 Batch 4B-2 的原版风险等价语义取代。Gameplay `verified` 仍取决于四个永久回归 ID。

### Batch 4A：交易入口与商人批量服务

- D-07 用默认关闭的设置过滤“最终商人当前没有任何可交易条目”的对话选项；只收窄原版 `CanTradeEvent.Check=true`，异常时 fail-open。
- D-07 不调用会执行 `Seen()` 的 `TradeUI.GetObjects`；逐项使用原版 trade-mode eligibility，并以 `try/finally` 恢复全局 `TradeUI.ScreenMode`。
- D-08 在现代 TradeScreen 增加交易界面级 `Repair all` / `Recharge all`；扫描根永久固定为 `The.Player`，不从当前选中物品的 `Holder` 推断。
- D-08 V1 只处理可见背包、装备和可见嵌套容器；排除 hidden、natural/default body object 与已安装植入物，并按对象引用去重。
- 价格、维修事件、充能部件、水支付和堆叠拆分沿用原版规则；堆叠可充电物按每个单位规划和收费。
- 执行采用“逐项提交、允许部分完成”：每项前重新验证；普通失效跳过，水不足或未知异常停止；已完成项不手写回滚，最终报告完成、跳过、失败、实际支付和可能半提交。
- 不依赖 `More Modding Goodies!`，不复制无许可证 Workshop 源码，不使用 popup suppression 或 async-state-machine transpiler。
- 检测 Workshop `3395418832` / `3424547553` 的活跃实现；外部实现已接管时不重复注册相同功能，并明确 Qud Autopilot toggle 不能关闭外部补丁。
- 三个新设置通过一次严格 settings v1/v2→v3 迁移加入：空交易选项过滤默认关闭、批量商人服务默认关闭、总价确认默认开启。

代码完成条件：`trade_prompt_availability` 与 `bulk_vendor_services` 的编译/静态断言通过；现代 TradeScreen 没有新增 IL transpiler；存档只产生原版维修、充能和水转移结果。Gameplay `verified` 仍需 disposable-save 矩阵。

### Batch 4B：维护性校正与原版风险等价简化

- 状态：4B-0/4B-1/4B-2/4B-3 均 `implemented`。P0-11、settings/request hot path、事务包装瘦身与逐文件迁移已通过隔离/静态验证；真实游戏仍待验证。
- 回滚锚点：`9e65136`；不整体 revert 或重写旧历史。
- 4B-0：已修复 fresh-install 模板指纹与 primary/LKG/备份清理成功语义；隔离 harness 50/50，全 Scripts 编译 0 warning。
- 4B-1：已缓存 settings/migration readiness/core directory initialization；专用目录按需创建，并发 logger 可重入地串行写入；每个同步 request 只取同代 settings/rules 和一份显式 SafetyContext，安全模式最多扫描一次 hostile；隔离/静态 harness 66/66。
- 4B-2：已删除 liquid 字段 rollback/process-lock；已瘦身 Charge/Safe Stack/Unload，恢复手动 Charge 与 Unload 的真正逐项批量语义。三组 harness 共 104/104。
- 4B-3：已将全局迁移改为逐文件幂等；有效 Local 权威，无效 Local 原字节保留并只封锁本文件；completion marker 仅诊断，v1 证据只读/v2 namespace；ambiguous approval 只覆盖 `BackupVerified` review-ready 集合，且要求 v2 JSON + Markdown 持久化并由 approval 路径读回核对；settings v1/v2→v3 使用精确备份 + SHA 重验 + 正常 writer；Legacy Options 三 ID 只读诊断且无 runtime gate。Harness 72/72。
- 四个子门必须独立 review/测试/提交；完整边界见 `Docs/MaintainabilityAudit.zh-CN.md`。

完成条件：fresh install 不再被官方模板误封锁；用户 Local/legacy/backup 字节不丢失；高频 getter 不重复解析同一 snapshot；游戏对象事务为原版风险等价、首错停批、不手写回滚；修订后永久回归通过。

### Batch 5：观察、markers 与 journal

- Display marker 变为纯格式化。
- observation 移出 display event。
- 修复 journal reentrancy 和 per-save 外部状态。
- 重建 merchant/restocks/trainer/ritual/quest 信号。

完成条件：正负例矩阵和 note 清理测试通过。

实施结果：5.1–5.4 已静态收口。Display 只读已发布 settings/signal snapshot；可靠 signals 被 marker、notes 与 Zone Trade 共用；自动 note observation 位于 no-throw PlayerTurn boundary，默认关闭时在扫描前返回。Core/settings/catalog 初始化失败按 live game + GameID 进行 10 turn backoff 重试；important/location transient cache 跨存档重置，两类 note 都保留手动入口与 cleanup。Batch 5 harness 50/50、全 Scripts 编译通过；真实 journal、UI、切档与第三方 mod 矩阵仍待验证。

### Batch 6：Wiki 与 Psychometry

- 状态：`implemented`；Batch 6 隔离/源码边界 harness 66/66，真实 UI/gameplay/save/第三方 mod 仍待验证。
- Local Wiki 共享 disclosure gate 覆盖总开关、默认关闭 spoiler toggle、action/handler/final renderer 三层，Structured Preview 与 nested object 同步脱敏或显式 `[SPOILER]`。
- item action 在原版 handler 前消费，不再新写 bookkeeping 属性；只读 popup 不主动退出 inventory。
- Mass Psychometry 只有原版 ability 入口：预飞 N→首次确认→恰一次原版 Activate→重新规划→只在集合变化时二次确认→逐项 live revalidation/原版 recipe state。
- 真实 modern/classic inventory/context 返回、confused/cooldown/Reality Distortion、Sundries 单独/共存、recipe 存档与卸载后读档均列入 disposable-save 矩阵，不因 66/66 隔离断言改标 gameplay `verified`。

### Batch 7：日志与性能

- 状态：`implemented`；Batch 7 harness 56/56、全 Scripts 编译通过，真实 UI/gameplay/Workshop/性能仍待验证。
- 外部 log dedup 和 vanilla filtering 已完全拆分；全局 Terse 与无效 liquid patch 已删除。
- Watervine 只在 exact-blueprint + 无 runtime `SeenMessage` + 非 important + 无 `Brain` 的 `SkipInPassingBy` 层跳过，任一查询失败 fail-open；blocked path 只替换普通地面唯一 message call，同 GameID/zone/player/blocker/text 按最后显示行 3-turn 窗口折叠。
- IL 锚点/opcode/call 失配 fail-open，thread context finalizer 必定恢复外层，process cache 用弱引用；logger exact duplicate 在 format/key/List/file/Unity 前返回，并保留 Clear/session、cross-level、reentrant 与并发顺序。
- 真实长时性能基线尚未建立，不能只凭 56/56 隔离断言推导帧时或日志体积改善。

### Batch 8：Tidy 事件触发

- 状态：`implemented`；Batch 8 harness 59/59、全 Scripts 编译与旧 harness 回归通过，真实 gameplay 待验证。
- 永久保留手动按钮，默认关闭的单一 zone/rest 自动 toggle 已接入；废弃 pickup 后自动触发，不把旧 true 值迁移为新开关 true。
- 使用真实 playable ZoneID 变化和经过玩家 `PassTurn` 的 `r`/`r+`/`z` 会话结束排队；会话后手动取消算完成，威胁/hostile/成功正伤害移除 rest reason。
- 下一 PlayerTurn 在调用前单次消费；合并同时 reason。非 playable、busy AutoAct、settings/safety gate、异常和敌对打断均不延迟补跑。
- 调度状态只在进程内，绑定 live game 引用 + vanilla GameID，不写存档/外部 state。手动和自动触发仍需分别实机验证液体/堆叠事务。

### Batch 8A：Auto-dig API spike 与稳定回退

- 状态：`implemented`；Batch 8A harness 53/53、全 Scripts 编译通过，gameplay 待验证。
- 原版 auto-equip assistance 已接入：当前 DLL 的 12 个 exact Move call 只包装前 10 个 direct player movement，后 2 个 `CmdAttackNearest` 保留，漂移 fail-open。一次 bump 只装备并无条件截断，下一次 bump 由 vanilla 挖掘。
- 资格只覆盖手动默认水平 Move、无 creature/door 的 solid diggable wall，以及 direct inventory 中 valid/nonhidden/identified、ready 的原版 MeleeWeapon+DiggingTool+Drill。AutoMove/Confused/AutoAct/autoexplore 不命中。
- Nonpersistent contextual attack 已调查并判定无法在既定边界内安全实现，保持默认关闭且无生产执行路径；没有修改对象结构、pathability、装备关系或引入 token。
- Disposable-save 仍需覆盖装备槽、诅咒/不可卸装备、Pickaxe、Nanopneumatic Jackhammer、电池、EMP、损坏、敌对建筑后果、Workshop `3602041641` 和卸载。

### Batch 9：卸载与发布候选

- 状态：`in progress`。`main` 已收纳 Batch 0–8A；manifest 的 `Scripts`/`XML` 加载根已由真实 65-file compile/Harmony/menu/save 验证。该会话暴露的双 by-ref Autoexplore wrapper 卡死已前向替换为单一 item-event return hook；当前 66 个生产脚本编译、Batch 3 hotfix harness 30/30 及全部既有 harness 已通过，修复后的真实 autoexplore 待验证。
- `Directories` 只约束游戏 loader，不约束 Workshop uploader；正式发布必须从 staging/preflight 仅打包运行资产，不能把 `Tools` 或本地 `bin/obj` 当作可发布内容。
- 扩展有限 footprint scan 并修正文档措辞。
- 执行三类卸载存档矩阵。
- 重新核对默认配置、manifest 版本和 release notes。
- 所有 P0/P1 有明确 pass 或公开 known limitation 后才形成 release candidate。

## 11. 明确不做的事情

- 不开始 Milestone 9 自动战斗。
- 不恢复 ammo recovery。
- 不做 Steam Deck 特化。
- 不合并混合液体。
- 不恢复全 blueprint 实例化模拟。
- 不用 GitHub API 低级提交绕过正常 push。
- 不为了快速实现 Auto-dig 添加 Digging part/ability 或修改 pathability。
- 不在修复时顺手改变游戏平衡或扩大自动交易范围。

## 12. 已确认的产品决策

以下决策于 2026-07-11 确认，后续实现不得自行改回未选择的备选方案。

### D-01 Tidy Pack 自动触发

- 永久保留手动运行按钮。
- 增加一个默认关闭的 toggle，同时控制 zone change 和休息后自动整理。
- 真实 playable zone 变化才触发；读档、同 zone 重激活和 world map 本身不触发。
- Rest 只认 `r`、`r+`、`z`；普通 Wait 和 Make Camp 不算。
- 休息至少经过一回合后，正常完成或手动取消都算“休息后”。
- 敌对打断时跳过并清 pending，不在战斗后补跑。
- 不再使用 pickup 后触发或每天一次策略。
- 下一 PlayerTurn 如果仍有 busy AutoAct，当次消费并跳过，不保留到后续空闲边界。

### D-02 Auto-dig 产品范围与回退

- 优先保留完整原版挖掘/Drill/Combat 事务。
- 单次 contextual attack 研究已经完成；因为无法在不改对象/装备关系时指定背包工具并完整保留原版攻击链，结论为 `deferred`，默认关闭字段不进入生产执行。
- 稳定回退已实施：用原版事务自动装备工具，本次只装备，下一次 bump 再挖；AutoEquip 开始后所有返回/异常都截断当前 Move。
- 不自动恢复原武器；如以后需要恢复，也必须是下一次独立的原版装备动作。
- 当前 DLL call-site 数量/签名漂移时整组 fail-open 为纯 vanilla Move；这是版本升级的最终回退，不猜测未知 IL。

### D-03 Local Wiki 与未鉴定物品

- 保留 Local Wiki 总开关。
- 新增一个默认关闭的玩家 toggle，决定是否对未鉴定物品开放完整 blueprint/XML。
- 开启时明确提示 spoiler；关闭时不得通过 context handler 或直接命令绕过。
- 实施状态：Batch 6 已把该决策扩展到 action/handler/final renderer、Structured Preview 和 nested object；隔离检查通过，真实 UI 仍待验证。

### D-04 Quest marker 语义

- `[quest]` 只表示与当前已接任务有可靠直接关系。
- `[quest-giver]` 单独表示静态可能提供任务的对象。
- 无可靠 active quest 信号时不猜测。

### D-05 用户配置迁移位置

- 可变配置迁到 `DataManager.LocalPath("QudAutopilot/...")`。
- mod 目录保留只读说明，指向实际配置位置。
- 迁移先 dry-run、来源分类和备份；ambiguous 文件等待确认。
- 跨读档影响行为的外部状态按 `GameID` 隔离。

### D-06 临时安全封锁与回滚

- Batch 0A 曾暂时关闭手写换电池事务、自动 journal note 写入和未验证的液体 transfer；Batch 4/4B 已用正式原版风险等价路径取代 Charge/liquid 固定封锁，Batch 5 已用独立 observation 取代 journal display-path 封锁。
- 配置与用户数据全部保留；只有仍被显式封锁的功能显示 `safe-paused`。原版事务的非原子失败应报告 `possible-partial` 并停批，不因为 mod 无法证明强原子性而永久封锁同类功能。
- 每个问题使用独立小 commit 和 feature gate；实验默认关闭。
- 配置迁移保留原文件、备份、last-known-good 和迁移报告。
- 运行时失败 fail-stop，不在同一动作自动重试。
- 实现无法满足验收时，回退上一安全 commit、稳定原版方案或 safe-paused；允许明确记录边界后采用用户确认的原版风险等价路径，但不恢复绕过原版的旧手写实现。

### D-07 空交易选项过滤

- 保留原版对话系统和最终解析出的 `Trader`；只在原版已经允许交易、Actor 是玩家且 Trader 不是玩家带领对象时检查。
- 没有有效 trade-mode 条目且 `AllowTradeWithNoInventoryEvent` 未特许时隐藏选项；补货后立即恢复，不缓存商人库存结果。
- 默认关闭；异常或未知对象一律 fail-open，保留原版入口。
- 不以当前库存定义 `[merchant]` 或 `[restocks]`，不调用 `Seen()`，不写 NPC/物品或存档状态。

### D-08 商人批量维修与充能

- 默认关闭；启用后在现代交易界面提供两个界面级动作，不加入单件物品右键菜单。
- 维修/充能对象永远来自玩家可见物品树；商人侧选择、当前行和 `GO.Holder` 不改变扫描根。
- `Recharge all` 的 all 表示堆叠中的每个单位，逐单位按原版公式收费，不提供免费充能。
- 默认显示候选数量和预计总价；独立 toggle 可关闭总价确认，但不能关闭逐项资格、余额和对象归属复核。
- 接受原版事务本身的非原子边界；本 mod 不承诺全批原子性，不在半提交后伪造回滚或继续扩大损失。
- V1 先支持现代 TradeScreen；经典 TradeUI 只有在独立讨论并接受一个窄命令分发补丁后再加入。

### D-09 维护性简化与回滚边界

- 不整体 revert 自 `0d3faf0` 至 `9e65136` 的安全重构，不重写已有历史。
- 以 `9e65136` 为可回滚 checkpoint，在后续独立小 commit 中前向简化。
- 保留 Local 外置配置、严格 schema、单文件原子写、升级前精确备份、FeatureGate、原版 veto/API 和稀有/未知/混合液体硬排除。
- 游戏对象路径取消强于原版的字段级 rollback；改为逐项原版事务、首错停批、准确 partial 报告。
- 配置单文件原子写与游戏对象事务不混为同一种“原子性”要求。

## 13. Definition of Done

一项工作只有同时满足以下条件才可标为完成：

- 代码只改变已讨论范围；
- 原版 veto 和所调用事务/API 的语义得到保留；无法取得完整外层 action 时，已接受的子事务事件缺口必须作为 `known limitation` 公开并进入兼容测试；
- 配置写入必须保持单文件原子替换和升级前精确备份；游戏对象路径不得增加原版之外的对象 mutation，异常后首错停批并准确报告 partial，不以字段级 snapshot 伪造强原子回滚；
- 总开关关闭时行为与 vanilla baseline 一致；
- 相关自动或手动回归项目通过，并记录游戏版本与 commit；
- 未向存档加入 Qud Autopilot 自定义持久类型；
- Milestones、TestPlan、用户指南、规则或卸载文档已按影响同步；
- `git diff` 不包含用户未授权的配置删除或无关修改；
- 提交可独立 review，必要时可独立回退。

## 14. 建议的首次实施范围

产品决策已经确认。开始实施时，建议第一次代码交付只包含：

1. Batch 0 的测试/状态骨架；
2. Batch 0A 的临时 P0 安全封锁；
3. 对现有配置只做只读来源分类和迁移 dry-run 报告，不移动或删除文件。

这一范围不会声称已经修复配置污染、库存事务或 journal 架构；它只建立可复核基线，并让已知高危事务在正式修复排期中不可触发。默认模板净化必须等来源分类、备份和迁移策略确认后在 Batch 1 完成。CommandEvent 与总开关进入 Batch 2，Autoget 与 pickup 进入 Batch 3，分别 review，避免一次 diff 过大。
