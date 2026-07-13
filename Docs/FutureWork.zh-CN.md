# Qud Autopilot 未来工作

更新日期：2026-07-13

状态：研究结论与候选路线，不构成本轮代码实施授权。

## 1. 安全纯液体扩展

### 当前状态

当前生产代码只接受六种 canonical pure liquid：

`water`、`blood`、`oil`、`honey`、`cider`、`acid`。

每笔执行仍使用一次原版 `MixWith`，并保留容器、holder、important/quest、sealed、functional part、collection veto 和 possible-partial 边界。

`acid` 是当前实现中的历史危险例外。若采用新的“危险液体完全不处理”产品规则，未来代码必须把它从默认自动执行范围移除。

### 为什么不能接受所有注册液体

当前游戏程序集共有 27 个 vanilla `BaseLiquid` ID。不能把 `LiquidVolume.isValidLiquid(id)` 或 `BaseLiquid.SafeContainer` 当作“可自动整理”的充分条件：

- danger flag 能识别 acid、lava、neutron flux，但漏掉 warm static；
- warm static 即使以纯液体倒入封闭容器，也可能通过原版 callback 施加 `ContainedStaticGlitching`；
- neutron flux 可触发 `NeutronFluxPourExplodesEvent`；
- lava 会通过 filling path 改变容器温度；
- `SafeContainer` 只表示材质兼容，不代表普通、无副作用、非任务或低价值；
- 原版没有统一的 rare/quest/special 元数据；价值阈值也会漏掉 convalessence 和 proteangunk；
- mod 可以新增液体或同名替换 definition，不能因为 ID 看起来熟悉就执行。

### 推荐的版本化分类

自动处理的 18 种已知普通纯液体：

- `algae`
- `asphalt`
- `blood`
- `cider`
- `gel`
- `goo`
- `honey`
- `ink`
- `oil`
- `ooze`
- `putrid`
- `salt`
- `sap`
- `slime`
- `sludge`
- `water`
- `wax`
- `wine`

硬排除、不得进入 group/preview/transaction 的危险液体：

- `acid`
- `lava`
- `neutronflux`
- `warmstatic`

默认跳过的稀有、永久效果或任务特殊液体：

- `brainbrine`
- `cloning`
- `convalessence`
- `proteangunk`
- `sunslag`

后五种的同-ID transfer 未必立即伤害玩家，但原版缺少可靠的统一“可自动整理”信号；普通 waterskin 也未必带 QuestItem/important 标记。基于当前卸载和平衡原则，它们继续由玩家手动处理。

未知、新 vanilla、mod-provided 和同名 replacement 全部 fail-closed。混合液体永远不处理。

### 推荐判定顺序

1. `ComponentLiquids` 恰好一个条目且比例为 1000。
2. registry 有效、definition 非 null。
3. definition 类型来自游戏程序集，不来自 mod assembly。
4. ID 位于当前游戏 build 的已分类表；未知直接跳过。
5. 原版 contact/drink danger 查询为 false。
6. hard deny 再次排除 acid/lava/neutronflux/warmstatic。
7. external config include/exclude；exclude 优先。
8. source/target 分别通过 `SafeContainer`、holder、important/quest、sealed、functional part、collection veto 和 live revalidation。
9. 每笔只调用一次 `MixWith(..., UseTempSplit:false)`。
10. false/异常/后置不符时首错停批，保留并报告原版 partial。

### 配置与迁移

不能静默把用户现有的六-ID `includeLiquids` 解释成全量安全组。未来批次应：

- 升级 liquids schema；
- 增加显式 policy/category 版本；
- 保留用户原始 v1 文件和精确 backup；
- 新默认只应用于没有用户配置的 fresh install；
- 同步 packaged fingerprint、strict schema 和自动 harness；
- 让旧显式 `acid` 配置在升级报告中显示为危险/停用，而不是悄悄执行或删除。

迁移 fixture 不能只使用当前 packaged 六-ID v1。本机真实历史 v1 形状曾包含 `acid`、`lava`、`other`，exclude 还出现 `neutronflux` / `neutron flux` alias。未来迁移必须：

- 把 `acid/lava` 明确报告为危险停用；
- 绝不把旧 `other` 静默解释成“所有 safe liquid”通配符；
- 保留并审阅 unknown category 和 alias 原字节；
- 只有玩家明确接受新 schema 后才生成新的 known-safe policy。

### 测试门

- 27-ID 分类恰好覆盖当前 vanilla registry；
- 四种危险液体零 `MixWith`，且无 explosion/glitch/temperature side effect；
- 五种特殊液体默认跳过；
- 18 种普通液体逐项测试纯度、SafeContainer、collection veto、守恒、partial 和卸载重载；
- 未知、新 ID、mod liquid、同名 replacement fail-closed；
- 旧 v1 Local 配置迁移保持原字节和明确审阅；
- mixed liquid 永远不进入 preview。

## 2. Auto Charge 热路径

真实会话中，日志层压缩了 3295 条重复的空 charge-rule load 消息。未来优化只减少反序列化、物化、分配和日志调用：

- cache key 包含 path、schema kind、content SHA、profile 和 settings generation；
- 空规则也缓存；
- 显式 reload、文件 SHA 或 profile 改变时失效；
- 没有 replacement 时不输出完整 report；
- 不改变 cell 选择、动作数、能量、veto 或 partial 语义。

高价值 cell 策略需要另行产品讨论。当前日志证明空规则默认选择可能使用 biodynamic/antimatter cell；事务成功不能替代价值保护。

## 3. Tidy 日志体积

Zone/rest 触发本身符合已确认产品规则。未来可把“0 transfer + 0 stack reduction”的成功报告压成单行；只在有变化、skip、possible-partial 或 debug 模式时输出完整清单。

## 4. 独立项目边界

### QudTweaker appearance

角色外观修改属于 QudTweaker，不并入 Qud Autopilot。研究和测试矩阵见：

`../../QudTweaker/Docs/Appearance-Roadmap.zh-CN.md`

### 低打扰 / 敌意调整 Mod

该需求必须建立独立 mod ID/repository。Qud Autopilot 只保留自己现有且仍待测的 autoexplore distant-hostile filter，不扩展为全局等待/休息/敌意系统。

独立项目 research prompt 归档在：

`ExternalProjectPrompts/LowDisturbanceHostilityMod.prompt.zh-CN.md`
