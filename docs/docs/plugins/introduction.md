---
title: 插件简介
description: 了解插件在 LazyTuiHub 中的角色、四种插件形态的选型边界以及可对照的完整参考源码。
sidebar_position: 1
---

LazyTuiHub 宿主只保留最小身份认证、权限求值与任务调度内核；阅读器、游戏库、图库、音频库、日历以及所有第三方平台数据源都以插件形式装配。对开发者而言，插件就是一个标准的 .NET 10 类库（可按需内嵌前端脚本），数据空间隔离、路由鉴权、静态资源托管与无损启停全部由宿主兜底。

## 你应该写哪一类插件

不同目标对应的最小接入面截然不同，不必一开始就搭建整套数据库和前端页面：

| 形态 | 适用场景 | 起点 |
| --- | --- | --- |
| **独立全栈插件** | 新增个人领域模块（日记、书签、账本等），拥有独立表、接口与侧栏界面 | [创建并运行插件](./building-plugins/create-a-plugin.md) → [Web 前端集成](./building-plugins/frontend.md) |
| **无头自动化插件** | 定时同步、外部 API 流水线、多节点故障切换或 CLI 批处理 | [创建并运行插件](./building-plugins/create-a-plugin.md) → [工作流与后台任务](./core-services/workflows-and-tasks.md) |
| **官方领域扩展** | 为 `Games` / `Gallery` / `Audio` 补充新平台资料库、账号同步或本地探针 | [扩展官方领域库](./extending/domain-providers.md) |
| **认证与权限 SPI** | 接入外部 SSO、反向代理信任头或自定义权限编译策略 | [扩展认证与权限 SPI](./extending/auth-and-permissions.md) |

## 参考示例与官方插件源码

文档专注讲清设计边界与推荐做法；需要完整工程作为参照时，可直接对照仓库源码：

- **综合第三方示例**：`examples/LazyTuiHub.Plugin.Examples.DailyJournal`（及集成测试 `tests/LazyTuiHub.Tests/Plugins/DailyJournalExampleTests.cs`）——仅依赖公开 SDK，演示 SQLite、跨插件汇总、OpenRouter 三段式工作流、定时任务与零依赖原生 TypeScript 页面。
- **官方领域扩展参考**：单域资料库对照 `Vndb`、`Danbooru`、`MusicBrainz`；跨 Games／Gallery／Audio 的多域扩展对照 `Steam`、`Gog`、`Bangumi`。
- **官方核心域参考**：定时抓取对照 `Rss` 与 `Articles`，只读插件日历账本对照 `Calendar`。
