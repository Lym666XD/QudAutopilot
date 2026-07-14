# 配置文件位置

此目录只包含随 Mod 发布的只读模板。不要在这里维护个人规则或运行状态。

游戏初始化后，可变数据位于 `DataManager.LocalPath("QudAutopilot")`，典型结构：

```text
CavesOfQud/Local/QudAutopilot/
├── rules/
├── state/
├── validation/
├── logs/
├── backups/
└── migration/
```

- `state/<GameID>/` 使用原版存档 ID 隔离需要隔离的外部状态，不向存档添加 Qud Autopilot 自定义类型。
- 有效 Local 文件权威；无效文件保留原字节并只暂停自身。迁移和写入按文件隔离，使用严格 schema、来源 SHA、精确 backup 和原子提交。
- `automation_settings.json` 当前为 v3；旧版本先备份再升级。
- 拆解只把 exact-blueprint-only 旧规则一次性迁移到 settings allowlist；旧规则文件不改写。
- `liquids.json` 固定只允许 18 种已分类普通原版纯液体；配置不能放开危险、特殊、mixed、unknown、Mod 或同-ID replacement。
- LKG 只用于诊断/明确恢复，不会在主配置损坏时静默执行破坏性动作。

当前规则语义见 `../Docs/RulesAndPipelines.zh-CN.md`；状态和验证见 `../Docs/Validation.zh-CN.md`。
