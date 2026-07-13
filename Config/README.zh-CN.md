# 配置文件位置

此目录只包含随 mod 发布的不可变模板。物品 action 规则没有启用的个人条目；`liquids.json` 记录固定 18 种普通原版纯液体、water reserve 与保守容器默认值。Qud Autopilot 不再把用户配置、运行状态、测试记录或日志写入 mod 安装目录。

实际可变数据由游戏初始化后通过 `DataManager.LocalPath("QudAutopilot")` 解析，典型位置为：

```text
CavesOfQud/Local/QudAutopilot/
├── rules/
├── state/
├── validation/
├── logs/
├── backups/
└── migration/
```

其中 `state/<GameID>/` 只使用原版存档 ID 隔离跨读档状态，不会向存档写入 Qud Autopilot 自定义对象、part、effect、ability 或 game system。

升级迁移按文件独立处理。有效 Local target 永远权威；无效 Local target 原字节保留并只暂停对应文件。target 缺失时，known packaged/default 可独立初始化；用户修改的 legacy 文件必须先建立并验证内容寻址 backup。一个文件的 schema、backup、write 或 report 失败不会封锁无关文件。

确认操作只覆盖玩家刚审阅、来源与精确 backup 均仍有效的 fingerprint 集合；写入前重验来源。若来源在分析/确认后漂移，本轮保留 legacy 原位并 fail/withhold，强制重新分析和审阅；新一轮批准前再为新来源建立精确 backup。Completion marker 只作诊断，不是全局 gate。损坏配置不会被宽松默认值或 last-known-good 静默替代执行。

`automation_settings.json` 当前 schema 是 v3。v1 或 v2 来源升级前会在 `backups/automation-settings-schema-v3/` 保存名为 `v<来源版本>-<sha>.json` 的逐字节精确副本并复核来源 SHA；转换后的设置再走正常 strict validation、来源冲突检查和原子 writer。Schema upgrade 不新写独立 migration report。v3 新增以下严格布尔字段，升级默认值固定为：

```text
trade.hideEmptyTradeConversationOption = false
trade.bulkVendorServices = false
trade.confirmBulkVendorServicesPrice = true
```

v2 文件若只混入其中一部分字段会被严格 schema 拒绝，不会被猜测补全。直接从 v1 升级时会同时应用既有的保守 v2 决策，再一次写成 v3；编辑期间若源文件变化或消失，保存会拒绝覆盖。早期 prepared/completed schema 报告和 `migration/automation-settings-v2.json` 只作历史恢复证据，不再作为 gate，也不会被 schema upgrade 改写。

拆解产品策略的一次性迁移使用 `backups/disassembly-policy-v1/` 与 `migration/disassembly-policy-v1.json`。它先逐字节备份 settings 和旧 `rules/disassemble.json`，再只把当前 profile 的 enabled exact-blueprint-only 旧规则导入 `automation_settings.json`；旧规则文件不会被改写，bits/tier/模糊/复合规则不会导入。完成记录防止玩家日后删除 allowlist 项时被旧文件重新加回。

`liquids.json` 继续使用 v1 schema 以兼容现有 Local 文件。运行时固定接受 `algae/asphalt/blood/cider/gel/goo/honey/ink/oil/ooze/putrid/salt/sap/slime/sludge/water/wax/wine`，不再用 `includeLiquids` 扩大或缩小该表；`excludeLiquids` 可 opt-out，`reserveDrams` 继续生效。危险、特殊、mixed、unknown、mod 和同-ID replacement 不可通过配置启用。

## 当前写入语义

- `liquids.json` packaged fingerprint 与当前发布模板同步。
- Primary 原子提交成功即视为写入成功；随后 LKG 刷新失败只记录 best-effort warning。
- LKG 不会在主配置损坏时静默替代它执行破坏性动作。
- 严格 schema、单文件原子 replace、升级前精确 backup 和来源 SHA 冲突保护继续保留。
- 迁移历史证据位于 Local 的 `migration/` 与 `backups/`；当前代码状态见 `Docs/ValidationResults.zh-CN.md`。
