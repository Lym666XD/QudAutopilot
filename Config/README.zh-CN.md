# 配置文件位置

此目录只包含随 mod 发布的不可变模板。物品 action 规则没有启用的个人条目；`liquids.json` 保留明确的保守手动默认值。Qud Autopilot 不再把用户配置、运行状态、测试记录或日志写入 mod 安装目录。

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

升级迁移会先在 `backups/legacy-import-v1/` 保存逐字节副本并验证 SHA-256；来源内容变化时使用内容寻址备份。所有候选都通过 schema、来源 hash、目标冲突和备份预检后才开始写入，任一候选失败时本轮不写任何 active target（诊断报告与备份除外）。确认操作绑定玩家刚刚审阅的 pending-hash 指纹；phase 2 只从该已验证备份/不可变 snapshot 写，并在写入前和完成标记前复核来源。确认快照之后才出现的新字节会保留原文件、另做 backup 并标为未应用，不会覆盖已确认目标。来源不明的规则只在玩家明确确认当前文件哈希后迁入；损坏配置不会被宽松默认值或 last-known-good 静默替代执行。

`automation_settings.json` 当前 schema 是 v3。v1 或 v2 来源升级前会在 `backups/automation-settings-schema-v3/` 保存名为 `v<来源版本>-<sha>.json` 的逐字节精确副本，并写入 `migration/automation-settings-v3.json` 迁移报告；保存完成前后都会复核来源/目标哈希。v3 新增以下严格布尔字段，升级默认值固定为：

```text
trade.hideEmptyTradeConversationOption = false
trade.bulkVendorServices = false
trade.confirmBulkVendorServicesPrice = true
```

v2 文件若只混入其中一部分字段会被严格 schema 拒绝，不会被猜测补全。直接从 v1 升级时会同时应用既有的保守 v2 决策，再一次写成 v3；编辑期间若源文件变化或消失，保存会拒绝覆盖。早期 v1→v2 的 `backups/automation-settings-schema-v1/<sha>.json` 与 `migration/automation-settings-v2.json` 仍作为历史恢复证据保留，不会覆盖新的 v3 报告。

## 当前已知迁移问题

2026-07-12 只读复审确认：当前 `Config/rules/liquids.json` 的 SHA-256 为 `bfb8b499...663f61`，但 legacy importer 仍硬编码旧发布指纹 `ed4b9f9a...3ae2929`。在没有 completion marker 的 fresh install 中，官方模板可被误判为 ambiguous 用户文件，全局 preflight 因而暂停所有默认配置初始化。这是 Batch 4B-0 的 P0 release blocker，尚未修复。

Batch 4B 将保留 Local 目录、严格 schema、单文件原子写、升级前精确备份和 settings 来源 SHA 冲突保护；全局生死开关将改为逐文件幂等迁移。完整审计见 `Docs/MaintainabilityAudit.zh-CN.md`。
