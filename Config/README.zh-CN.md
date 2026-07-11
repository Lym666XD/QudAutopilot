# 配置文件位置

此目录只包含随 mod 发布、不可变且默认关闭的规则示例。Qud Autopilot 不再把用户配置、运行状态、测试记录或日志写入 mod 安装目录。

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

升级迁移会先在 `backups/legacy-import-v1/` 保存逐字节副本并验证 SHA-256。来源不明的规则只在玩家明确确认当前文件哈希后迁入；损坏配置不会被宽松默认值或 last-known-good 静默替代执行。
