---
status: proposed
category: architecture
---
# MVP 框架职责与执行计划

[English](2026-11-17-mvp-framework.en.md) | 中文

## 有效契约与边界

MVP 合入 `main` 前所有技术与架构选择均保持临时性：以最终交付为目标自由替换原型代码、图定义与 SQLite Schema，不做历史原型兼容，同时遵守已冻结的仓库／API Note 生命周期（[项目约定](../../AGENTS.md)）。关联 MVP 契约见[节点执行](2026-11-17-mvp-node-execution.zh.md)、[可信插件](2026-11-17-mvp-plugins.zh.md)、[存储与 DAO](2026-11-17-mvp-storage-dao.zh.md)、[账户与访问控制](2026-11-19-mvp-account-identity.zh.md)和[多节点协调](2026-11-19-mvp-coordination.zh.md)。

LazyTuiHub 是遵循[API 传输与路由](2026-12-12-api-transport-and-routing.zh.md)的 C/S 单体应用：本地进程内直接调用 C# 服务，远程走常规 HTTP/JSON，推送流保留独立 SSE／WebSocket 边界。内部工作流端口不自动成为公开 API。

| 层级／模块 | 职责 |
| --- | --- |
| 业务插件 | 拥有领域表、业务不变式、应用服务、传输适配和可复用节点注册。RSS 拥有订阅、抓取记录和 RSS/Atom 解析（输出 `ArticleDraft`）；Articles 接收任意来源的 `ArticleDraft` 并拥有持久化文章标识、FTS5 索引与已读状态。 |
| 框架核心（`src/LazyTuiHub.Framework/`） | 维护通用数据关系、节点／连线声明与资源清单；生成并驱动计划（`NodeRegistry`、`PipelinePlanner`、`PipelineRunner`）；提供传输、同步交付、扇出、背压与执行诊断。 |
| 共享节点库（`src/LazyTuiHub.Nodes/`）与 Core 插件 | `LazyTuiHub.Nodes` 提供共享负载类型及 `Source`/`Transform`/`Sink` 注册辅助。`Core` 按普通插件机制实现 `builtin.timer` 与 `builtin.http-fetch`。 |
| 宿主与适配器（`src/LazyTuiHub/`、`src/LazyTuiHub.Plugins/`、`src/LazyTuiHub.Web/`） | 装配插件、在 SQLite 持久化工作流图（`WorkflowRuntime`），并通过 CLI、Web UI 和 Proto HTTP 暴露业务操作，无需终端用户理解图模型。 |

### 工作流组合、结果发布与执行计划

- **可选图组合**：插件可直接调用业务服务，也可用工作流组合操作（如 `rss.ingest` 在无硬插件依赖下连接 RSS 抓取解析与文章入库）。终端用户通过业务动作（如刷新订阅）操作而无需懂图；图查看与编辑（`--command workflow` 与宿主 `/workflows`）面向插件开发与排障。
- **Reader 领域不变式**：订阅在首次抓取前即落库（解析出源标题前先显示 URI 主机名；抓取标题与用户重命名覆盖分开存储，刷新绝不覆盖重命名；首次抓取失败保留订阅可重试）。文章按 `(source, 稳定条目 ID)` 去重更新，保留文章 ID 与已读状态；搜索将带引号文本经 FTS5 与来源、已读及时间谓词共同过滤。
- **事务性业务发布**：插件在单次数据库事务内原子提交业务变更与框架元数据／关系（[RSS 工作流](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssModule.cs) · [文章存储](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs)）。下游可在运行中立即消费内存流（按文章提交使中断后已入库文章可读，或按源整批提交）。
- **四层执行模型**：
  1. **逻辑工作流**：节点、具名端口、连线（`PipelineEdge`）、参数与附加 `requires` 资源，不含设备 ID 或搬运步骤。
  2. **资源清单**：各执行实例独立广告自身配置资源与导出的包级操作。
  3. **执行计划（`PipelinePlan`）**：校验端口、类型、交付模式、DAG 无环、资源绑定与落点。保存时即生成（保留缺失插件节点并附诊断），执行时按最新资源重算而不沿用过期假设。
  4. **运行进度**：瞬态运行事件，报告尝试实例、等待端口、组就绪、完成、取消与失败原因。

### 固定主节点与远程执行规则

- 固定主节点拥有全部计划、调度与受支持业务插件，离线时系统不可用；参与执行的工作节点须与主节点插件 ID 与版本一致，并独立广告资源。
- **本地优先回退**：主节点可本地执行时优先本地执行。可重复的单入单出流变换优先尝试本地，再按实例 ID 顺序尝试合格工作节点，按数据包在可用性故障（`UNAVAILABLE`）时切换候选，遇终态拒绝或取消立即停止。
- **归属绑定写操作**：绑定资源所有者的操作（如 `articles.store` 要求 `workspace.primary`）必须恰好存在一个合格所有者，缺失或冲突时阻断计划。协调器仅发一次应用级尝试，确认丢失时报告 `UnconfirmedExecutionException` / `OUTCOME_UNKNOWN`——超时绝不证明未执行。

## 关键设计取舍

- **两套独立关系模型**：持久化*数据关系*（跨插件引用对象而不把领域表压平为通用文档库）与节点端口间的*处理连线*相互独立。持久化对象 ID、运行期 `DataReference`（非分布式对象存储指针）和同步消息键各司其职。
- **领域自持语义**：框架核心绝不从节点名、RSS 类型或布尔标记推断幂等、去重或通用重试策略，由业务节点自行定义副作用与重试安全性。
- **进程内零拷贝与远程传值**：本地派发在只读约定下共享对象引用；远程派发传输类型化 JSON 负载与 `DataReference`，图状态、有界队列与同步组保留在协调器侧。
- **可解释性优先于黑盒日志**：计划说明落点、候选与不可达节点，运行进度定位阻塞节点、消息键和缺失端口。重放需要保留输入、配置、节点实现及实际同步输入消费顺序——重新抓取外部 URL 不是重放，记录运行也不等于恰好执行一次。
- **外部参考边界**：有选择地借鉴 ComfyUI（声明式节点与端口）、Ray Data（逻辑／物理计划与数据引用分离，不引入其对象存储）和 Flink（连续数据流与背压，不引入其检查点与事件时间体系）。

## 开放项与目标范围

当前实现已由 `demo:workflow`、`demo:rss`、`test:multinode`（Docker 非对称网络、按源容错切换、资源增删、远程写入主节点）与 `mise run test` 覆盖。后续迭代开放项：持久化运行历史与重放、容量调度与待对齐输入预算、计划执行中的动态成员变更、反馈环、跨设备同步端口以及按节点绑定 DAO 资源。
