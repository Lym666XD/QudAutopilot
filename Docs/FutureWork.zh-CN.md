# Qud Autopilot 未来工作

更新日期：2026-07-13

状态：只列仍未实施的候选路线；不构成后续代码实施授权。

18-ID known-safe pure-liquid policy 已进入当前实现，不再属于未来功能。当前语义与未完成的重启实测矩阵分别见 `RulesAndPipelines.zh-CN.md` 和 `TestPlan.zh-CN.md`。

## 1. Auto Charge 热路径

真实会话中，日志层压缩了 3295 条重复的空 charge-rule load 消息。未来优化只减少反序列化、物化、分配和日志调用：

- cache key 包含 path、schema kind、content SHA、profile 和 settings generation；
- 空规则也缓存；
- 显式 reload、文件 SHA 或 profile 改变时失效；
- 没有 replacement 时不输出完整 report；
- 不改变 cell 选择、动作数、能量、veto 或 partial 语义。

高价值 cell 策略需要另行产品讨论。当前日志证明空规则默认选择可能使用 biodynamic/antimatter cell；事务成功不能替代价值保护。

## 2. Tidy 日志体积

Zone/rest 触发本身符合已确认产品规则。未来可把“0 transfer + 0 stack reduction”的成功报告压成单行；只在有变化、skip、possible-partial 或 debug 模式时输出完整清单。

## 3. 独立项目边界

### QudTweaker appearance

角色外观修改属于 QudTweaker，不并入 Qud Autopilot。研究和测试矩阵见：

`../../QudTweaker/Docs/Appearance-Roadmap.zh-CN.md`

### 低打扰 / 敌意调整 Mod

该需求必须建立独立 mod ID/repository。Qud Autopilot 只保留自己现有且仍待测的 autoexplore distant-hostile filter，不扩展为全局等待/休息/敌意系统。

独立项目 research prompt 归档在：

`ExternalProjectPrompts/LowDisturbanceHostilityMod.prompt.zh-CN.md`
