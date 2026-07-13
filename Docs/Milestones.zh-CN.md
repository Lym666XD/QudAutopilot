# Qud Autopilot Milestones

更新日期：2026-07-13

## 状态语义

- `implemented`：实现存在。
- `smoke pass`：一次真实运行通过目标冒烟条件。
- `verified`：完成 TestPlan 中对应完整矩阵。
- `known limitation`：限制公开且可复现。
- `deferred`：明确不进入当前发布范围。

## 当前基线

- 分支/commit：`main` / `5192084`
- 游戏 loader：只加载 `Scripts`、`XML`
- 当前生产脚本：66
- 自动验证：606/606
- 真实运行：compile/Harmony/Commands/bootstrap pass；autoget item-event hook 命中后继续约 21 分钟并成功保存；旧 crash 指纹为零

完整证据见 `ValidationResults.zh-CN.md`。

## 模块状态

| 模块 | 状态 | 下一门 |
|---|---|---|
| Loader / Harmony / Commands XML | `verified` for `5192084` | 相关资源/签名变化时重开。 |
| 配置与逐文件迁移 | `implemented` | 空 Local 与实际升级 Local bootstrap；低层 fault injection 已自动化。 |
| Autoget / Pickup | runtime hook `smoke pass` | 三 Autoexplore 入口、veto、topology/energy/100 targets。 |
| Disassembly | `implemented` | 完整 action matrix；不能删减。 |
| Buy / Sell / Zone Trade | `implemented` | 现代/经典 UI、价格/水/负重、输入、stale/refresh、Workshop；不能删减。 |
| Vendor Repair / Recharge | `implemented`，默认关闭 | 现代 TradeScreen 价格、Count、partial、取消、共存。 |
| Reload / Charge / Unload | basic charge runtime pass；其余 `implemented` | veto、能量、事件、partial、高价值 cell 策略。 |
| Liquid / Safe Stack / Tidy | zone/rest `smoke pass`；事务 `implemented` | 当前六-ID 事务矩阵、剩余 rest/中断；未来安全纯液体另批。 |
| Wiki / Psychometry | `implemented` | UI、spoiler、RD、Sundries、recipe save。 |
| Markers / Journal | `implemented`；notes 默认关闭 | 信号、跨存档、cleanup、卸载。 |
| Message filters / logger | `implemented` | UI、Workshop、长时性能；charge rule hot path。 |
| Autoexplore | runtime crash hotfix `smoke pass` | 普通/adjacent/AutogetOnly、prep/stop reason、100 turns、其他 mod。 |
| Auto-dig | `implemented` | two-bump、装备/能量/Drill、Workshop/卸载。 |
| Physical uninstall | `not verified` | 三类 disable/remove/reinstall save。 |

## 已关闭的历史实施项

以下不再作为活跃 milestone 展开；只保留防回归：

- 个人规则从发布模板移除；
- 有效 Local 权威、无效 Local 单文件暂停、completion marker 非 gate；
- primary/LKG 结果分离；
- 旧 Protected Storage 退役；
- pickup 后 Tidy 退役；
- liquid split/field rollback/process lock 退役；
- 旧临时 Digging part/ability 方案退役；
- manifest 根目录扫描修复；
- by-ref Autoexplore method wrapper 修复。

## 已确认产品决定

- Tidy 手动按钮永久保留；一个默认关闭 toggle 控制 zone + `r/r+/z`。休息至少一回合后手动取消也算；威胁/伤害不补跑。
- Auto-dig 使用第一次 bump vanilla AutoEquip、下一次 bump vanilla dig，不自动换回。
- Wiki 未鉴定 spoiler 为独立默认关闭 toggle。
- `[quest]` 只代表 active quest 直接关系；潜在来源使用 `[quest-giver]`。
- 自动交易不确认 Offer。
- 对象事务逐项委托原版、首错停批、准确 partial，不手写强回滚。
- 可变配置在 Local，ambiguous migration 需要精确 backup/fingerprint/确认。

## Known limitations

- Autoexplore smoke 不能证明三入口/100 turns。
- Disassembly 和 Trade 仍无完整实机记录。
- Replace Cell / CheckStack 原版可能 partial。
- cell unload 子事务事件面小于完整 Replace Cell。
- footprint audit 不覆盖 unloaded zones。
- 当前 liquid 自动范围仍是六 ID，并包含历史危险例外 `acid`。
- charge rules 为空时可能选择高价值 cell；热路径会重复物化规则。
- Steam Deck 无测试环境。

## Future

- QudAutopilot：18 个 known-safe pure liquid；四危险硬排除，五特殊液体默认跳过；未知/mod fail-closed。
- QudAutopilot：charge rule cache 与无变化日志压缩。
- QudTweaker：独立 `qudtweaker:appearance`。
- 独立 mod：低打扰/敌意调整研究。

未来项目详见 `FutureWork.zh-CN.md`，不代表实现已授权。

## Deferred / cancelled

- 自动战斗：`deferred`
- Ammo recovery：取消
- 混合液体合并：取消
- Steam Deck 特化：取消
- 全 blueprint 实例化模拟：取消

## 下一验收门

1. Autoexplore。
2. Disassembly。
3. Trade。
4. Physical uninstall。
5. 其余模块按 TestPlan 风险排序补测。
