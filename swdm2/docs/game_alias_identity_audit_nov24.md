# 游戏别名身份纠正（2026-11-24）

本次仅纠正 `GameAliasTable` 的五个错误 AppId，保留展示名与全部别名。错误映射会使离线中文/英文联想进入另一个游戏；新增 `GameAliasIdentityTests` 对展示名及现有别名逐一断言唯一且正确的身份，不更改旧测试断言。

| 展示名 | 原错误 AppId | 正确 AppId | Steam 官方来源 |
|---|---:|---:|---|
| The Elder Scrolls V: Skyrim | 232290 | 72850 | [Skyrim 原版](https://store.steampowered.com/app/72850/) |
| Space Engineers | 237990 | 244850 | [Space Engineers](https://store.steampowered.com/app/244850/) |
| Green Hell | 816450 | 815370 | [Green Hell](https://store.steampowered.com/app/815370/) |
| The Forest | 489830 | 242760 | [The Forest](https://store.steampowered.com/app/242760/) |
| Tabletop Simulator | 1063730 | 286160 | [Tabletop Simulator](https://store.steampowered.com/app/286160/) |

以上官方页对应关系由主线程先前核实；本次使用该已确认事实，没有再次联网、操作年龄验证表单、构建或执行测试。Skyrim 对应原版，不能以特别版身份替换。此纠正不扩展为其他主页数据、VM或全表重审，最终回归由主线程统一执行。
