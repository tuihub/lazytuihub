---
status: proposed
category: architecture
---
# MVP 框架职责与执行计划

[English](2026-11-17-mvp-framework.en.md) | 中文

## 有效契约与边界

MVP 合入 `main` 前所有技术与架构选择均保持临时性：以最终交付为目标自由替换原型代码、图定义与 SQLite Schema，不做历史原型兼容，同时遵守已冻结的仓库／API Note 生命周期（[项目约定](../../AGENTS.md)）。关联 MVP 契约见[节点执行](2026-11-17-mvp-node-execution.zh.md)、[可信插件](2026-11-17-mvp-plugins.zh.md)、[存储与 DAO](2026-11-17-mvp-storage-dao.zh.md)、[账户与访问控制](2026-11-19-mvp-account-identity.zh.md)和[多节点协调](2026-11-19-mvp-coordination.zh.md)。

LazyTuiHub 是遵循[API 传输与路由](2026-12-19-api-transport-and-routing.zh.md)的 C/S 单体应用：本地进程内直接调用 C# 服务，远程走常规 HTTP/JSON，推送流保留独立 SSE／WebSocket 边界。内部工作流端口不自动成为公开 API。

| 层级／模块 | 职责 |
| --- | --- |
| 业务插件 | 拥有领域表、独立迁移、业务服务、传输适配与代码声明的工作流／节点。单插件本地单库 CRUD 直接调 Store；跨插件与跨节点操作默认走 Workflow，非工作流端点／服务保留给第三方插件或复杂状态逻辑作逃逸窗口。 |
| 框架核心（`src/LazyTuiHub.Framework/`） | 严格领域无关的执行内核，维护节点／端口／连线声明与资源清单，生成并驱动计划（`NodeRegistry`、`PipelinePlanner`、`PipelineRunner`），提供传输、同步交付、扇出、背压与执行诊断——绝不为官方插件定制特化方法。 |
| SDK 节点契约（`src/LazyTuiHub.Sdk/Nodes/`）与 Core 插件 | `LazyTuiHub.Sdk` 提供通用端口／流注册辅助（`INodeRegistration`、`INodeContext`、`StreamNodes`、`PacketOperation`、`ExecutionResources`，原 `LazyTuiHub.Nodes` 已并入 `Sdk`）。`Core` 按普通插件机制实现通用的 `builtin.timer` 与 `builtin.http-fetch` 节点。 |
| 宿主与适配器（`src/LazyTuiHub/`、`src/LazyTuiHub.Plugins/`、`src/LazyTuiHub.Web/`） | 装配插件、在内存持有激活插件代码声明的工作流（`WorkflowRuntime`），并通过 CLI、Web UI 和 Proto HTTP 暴露业务操作，无需终端用户编辑或理解图模型。 |

### 工作流产品边界、代码声明图与执行计划

- **核心使命与开发者模式只读查看**：Workflow 的核心价值是**为插件开发者简化跨插件与跨节点操作**。用户编辑工作流不是产品需求；可视化图查看（`/workflows`）作为边缘诊断能力保留高质量只读 DAG 与节点落位视图，由宿主设置中的**开发者模式**开关控制入口显隐（[Web 前端](2026-12-11-mvp-web-frontend.zh.md)）。普通单插件本地 CRUD 直接调用本地 DAO Store，不包装为两节点假管线。
- **内存态代码声明**：激活插件在冷启动时通过代码声明工作流，取消 SQLite `pipelines` 图持久化表与 `SaveWorkflow` 写入接口，确保插件升级重启后新拓扑立即生效，杜绝历史 `insert-if-absent` 旧图僵死。
- **沿用插件依赖归属而非无主契约串**：跨插件工作流连接严格沿用现有 `PluginRelation`（`Requires` / `CompatibleWith`、`PluginVersionRange`、`PluginAlias`）、真实 C# 端口载荷类型及每个 `PipelineNode` 上显式的 `PluginId` 归属——绝不另造无法识别从属插件的字符串总线。
- **Reader 领域不变式**：订阅在首次抓取前即落库（解析出源标题前先显示 URI 主机名；抓取标题与用户重命名覆盖分开存储，刷新绝不覆盖重命名；首次抓取失败保留订阅可重试）。文章按 `(source, 稳定条目 ID)` 去重更新，保留文章 ID 与已读状态；搜索将带引号文本经 FTS5 与来源、已读及时间谓词共同过滤。
- **本地事务持久化**：业务插件通过 `PluginRegistration.Storage` 与可选 `LazyTuiHub.Sdk.Sqlite` 工具在自身隔离存储中原子提交领域数据与 FTS5 索引（[存储与 DAO](2026-11-17-mvp-storage-dao.zh.md) · [RSS 工作流](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssModule.cs) · [文章存储](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs)），不触碰宿主 `workspace.db`，也不依赖全局 `DataCatalog` 协同注册。
- **四层执行模型**：
  1. **逻辑工作流**：代码声明的节点（携带显式 `PluginId`）、具名端口、连线（`PipelineEdge`）、参数与可选 `requires` 资源；`PipelineRunner` 支持管线边界端口直喂／直取，彻底消灭 `*.query` / `*.output` 假适配节点。
  2. **资源清单**：各执行实例独立广告自身配置资源、导出的远程操作以及内置实例标识资源（`instance:<id>`，工作区宿主额外广告 `workspace.primary`）。
  3. **执行计划（`PipelinePlan`）**：用唯一正交规则（`节点需求集合 ⊆ 实例资源集合`，含单次运行可选附加的节点 `requires` 约束以实现运行期定向调度）校验端口、类型、交付模式、DAG 无环与落点，执行时按最新资源实时重算。
  4. **运行进度**：瞬态运行事件，报告尝试实例、等待端口、组就绪、完成、取消与失败原因。

### 固定主节点与远程执行规则

- 固定主节点拥有全部计划、调度、本地工作区存储（`workspace.primary`）与受支持业务插件，离线时系统不可用；参与执行的工作节点须与主节点插件 ID 与版本一致，并独立广告资源。
- **统一多端口／多包远程执行**：`WorkerService`（基于兼容 Win7 SP1 的 HTTP/1.1 JSON）统一支持 `0..N` 输入与 `0..M` 多命名端口多包输出，解除此前仅限 `1 流输入 -> 1 流输出` 的限制，使 `0` 输入 `Source`、`1 -> N` 流展开与多端口输出均原生可跨节点执行。
- **本地优先回退与定向调度**：主节点可本地执行时优先本地执行。可重复远程操作优先尝试本地，再按实例 ID 顺序尝试合格工作节点，遇可用性故障（`UNAVAILABLE`）时切换候选，遇终态拒绝或取消立即停止；在单次运行附加 `instance:<id>` 约束时，通过同一资源规则直接落位至目标节点。
- **归属绑定写操作**：绑定资源所有者（如 `workspace.primary`）的操作必须恰好存在一个合格所有者，缺失或冲突时阻断计划。协调器仅发一次应用级尝试，确认丢失时报告 `UnconfirmedExecutionException` / `OUTCOME_UNKNOWN`——超时绝不证明未执行。

## 关键设计取舍

- **正交内核原语优先于业务特化辅助**：让 `LazyTuiHub.Framework` 彻底远离 HTTP、文件系统或特定插件业务逻辑，防止框架僵化，同时使官方与第三方插件都能干净地编排跨插件、跨节点任务。
- **领域自持语义**：框架核心绝不从节点名、RSS 类型或布尔标记推断幂等、去重或通用重试策略，由业务节点自行定义副作用与重试安全性。
- **进程内零拷贝与远程传值**：本地派发在只读约定下共享对象引用；远程派发传输类型化 JSON 负载，图状态、有界队列与同步组保留在协调器侧。
- **可解释性优先于黑盒日志**：计划说明落点、候选与不可达节点，运行进度定位阻塞节点、消息键和缺失端口。重放需要保留输入、配置、节点实现及实际同步输入消费顺序——重新抓取外部 URL 不是重放，记录运行也不等于恰好执行一次。
- **外部参考边界**：有选择地借鉴 ComfyUI（声明式节点与端口）、Ray Data（逻辑／物理计划分离，不引入其对象存储）和 Flink（连续数据流与背压，不引入其检查点与事件时间体系）。

## 开放项与目标范围

当前实现已由 `demo:workflow`、`demo:rss`、`test:multinode`（Docker 非对称网络、按源容错切换、资源增删、远程写入主节点）与 `mise run test` 覆盖。插件内存态代码声明工作流（移除 SQLite `pipelines` 表与 `SaveWorkflow`）、基于 HTTP/1.1 JSON 的通用 `0..N` 输入／`0..M` 多端口输出 `WorkerService` 与 `PacketOperation`、`instance:<id>` 自动资源广告、运行期节点 `requires` 约束、`PipelineRunner` 边界端口直喂／直取、无隐式写库副作用的 `rss.parse` 以及由设置「开发者模式」控制的只读工作流调试台均已落地。后续长期开放项：持久化运行历史与重放、容量调度与待对齐输入预算、计划执行中的动态成员变更、反馈环与跨设备同步端口。
