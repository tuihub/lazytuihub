---
title: 生命周期与隔离边界
description: 理解冷启动装配阶段、依赖版本矩阵、无损启停与卸载语义，以及数据空间和 lazytuihub:// 资源隔离模型。
sidebar_position: 2
---

宿主在冷启动阶段完成插件发现、依赖求值、事务迁移与能力激活。任一非必需插件校验或迁移失败只会被隔离为 `blocked` 或 `failed`，绝不拖垮整个工作区。

## 冷启动装配流程

```mermaid
flowchart TD
    S1["Migrate Host Track"] --> S2["Read Catalog & User Intent"]
    S2 --> S3["Discover Assemblies & Validate Manifests"]
    S3 --> S4["Topological Sort by Requires & Collect DI"]
    S4 --> S5{"Pending Plugin Migrations?"}
    S5 -- Yes --> S6["Create Pre-Upgrade Hot Backup"]
    S5 -- No --> S7["Activate Plugins & Run Per-Plugin Migrations"]
    S6 --> S7
    S7 --> S8["Mount Endpoints, Pages, Workflows & Start Tasks"]
```

宿主将**用户启停意图**、**程序集存在性**与**本次启动激活态**（`active` / `disabled` / `blocked` / `failed` / `maintenance` / `inactive`）分开存储——暂时移走 DLL 不会覆盖用户原先保存的启用意图。

## 依赖关系与版本校验

插件通过 `Requires` 或 `CompatibleWith` 配合可选的 NuGet SemVer `PluginVersionRange` 声明对等关系（配置语法见 [对等插件协作](../building-plugins/peer-plugins.md)）：

| 插件 A 对 B 的声明 | B 缺失或停用 | B 激活且版本匹配 | B 超出范围或未声明版本 |
| --- | --- | --- | --- |
| **`Requires`** | 阻断 A（`blocked`） | 先装配 B，再装配 A | 阻断 A 并报告版本差异 |
| **`CompatibleWith`** | A 照常独立激活 | 运行期可协作，装配顺序不限 | 阻断 A（防静默 ABI 失配）；B 照常运行 |

多节点集群要求所有工作节点安装的插件 ID 与版本号与主节点严格一致。

## 无损启停与显式销毁

LazyTuiHub 严格区分“隐藏功能”与“销毁数据”：

| 操作 | 行为边界 |
| --- | --- |
| **停用 / 缺失 DLL** | 隐藏页面、CLI 命令与工作流，API 与静态资产返回 `404`，停止后台任务；**完整保留**全部表、KV、迁移账本与文件，绝不触发钩子。 |
| **重新启用 / 恢复 DLL** | 自动补齐停用期间的新增迁移并沿用既有数据恢复绑定。 |
| **显式 `Cleanup`** | 仅在用户确认后运行 `registration.Hooks.Cleanup`（用于清空可重建缓存或磁盘导出），不触碰数据库表。 |
| **显式 `Uninstall`** | 先运行可选 `registration.Hooks.Uninstall`，随后宿主按前缀确定性删除该插件的全部表／视图与系统账本记录（即使已停用或 DLL 缺失；暂不删除磁盘 DLL）。 |

> **注意**：已停用插件的自定义 C# 钩子需通过本地 CLI 维护模式执行（仅加载钩子，不激活业务能力）。通过 `registration.Retentions` 授权的 KV 过期集合独立于启停状态持续按 TTL 清理。

## 标识、数据空间与 `lazytuihub://` 资源模型

整套隔离体系锚定在三个全局约定上：

- **插件标识**：采用全小写点分命名 `lazytuihub.plugin.<publisher>.<name>`；去掉 `"lazytuihub.plugin."` 前缀后即插件短键 `<pluginKey>`（如 `acme.bookmarks`）。SDK 在编译期生成 `PluginProject.Id` 常量，代码内无需硬编码字符串。
- **数据空间（Space）**：工作区内的多租户隔离边界（默认 `"local"`；`1..63` 位小写 ASCII DNS 标签，`"core"` 与 `"system"` 保留）。插件不直接接触用户账号或角色，只需面向请求绑定的当前空间读写。
- **资源 URI**：权限目标与跨插件深链共用同一语法：

  ```text
  lazytuihub://<space>/<pluginKey>[/<subpath...>]
  ```

  用于权限与授权编译的规范 URI 不得含 `?query` 或 `#fragment`（总长上限 `2048` 字符，可打印 ASCII）；用于跨插件跳转的深链可附带查询参数与锚点。

### 启动期防冲突硬约束

宿主在启动校验阶段强制拒绝以下跨界行为（命中任一项均标记插件为 `failed`）：

- 权限声明（`Pages.RequiredReadResource`、`FilesystemBrowsePermissions`、工作流节点 `DataAccess`）指向其他插件前缀；
- 在共享 DI 容器中注册未带 Key 的 `HttpClient` 或 `HttpMessageHandler`；
- 将 `DeclaredPage.Id` 设为保留字 `"assets"`；
- 直接写入宿主 `_sys_*` 元数据表（所有插件表与索引必须经 `PluginDb` 生成隔离前缀）。
