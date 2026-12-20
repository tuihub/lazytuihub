---
status: archived
category: architecture
superseded_by:
  - 2026-12-19-api-transport-and-routing.zh.md
---
# API 传输、Google AIP 采用与四象限路由

[English](2026-12-16-api-transport-and-routing.en.md) | 中文

## 状态与范围

本 Note 完整接续 [API 传输、Google AIP 采用与四象限路由（2026-12-13）](2026-12-13-api-transport-and-routing.zh.md)（并传递覆盖 [API 传输、Google AIP 采用与四象限路由（2026-12-12）](2026-12-12-api-transport-and-routing.zh.md)与 [Proto 契约与 HTTP 通信](2026-11-15-protobuf-api-contract.zh.md)，与[.NET 工具链与产品交付](2026-12-12-dotnet-toolchain-delivery.zh.md)共同确立现行交付基线），记录在将 `ControlService` 扩展至 26 个 RPC、落地带可选签名 `/media/*` 路由的 `Gallery` 与 `Audio`、将数据空间术语统一为 `Space`（`X-LazyTuiHub-Space`）、收敛紧凑 RFC 3986 资源 URI 语法并新增 `/open` 深链桥接与按空间和权限隔离的 SSE 广播之后的现行协议规范、Google AIP 采用基线、代码与参考文档生成链路以及四象限 URL 路由架构。

LazyTuiHub 是同时包含客户端与服务端的单体应用。进程内调用直接进入 C# 应用服务；远程调用经公网使用常规 HTTP/JSON（不要求公网客户端使用 gRPC），并按传统 C/S 应用处理网络故障。服务端以复杂业务逻辑为主而非纯 CRUD，代码生成负责契约与传输样板，C# 手写业务规则、授权、事务与工作流。产品与部署基线继续遵循[仓库初始化](2026-11-15-repository-initialization.zh.md)和[.NET 工具链与产品交付](2026-12-12-dotnet-toolchain-delivery.zh.md)。

## 四象限 URL 与协议架构

宿主将浏览器路由、宿主 API、插件 UI 资产与插件 API 划分为四个互不重叠的 URL 象限：

| 象限 | URL 命名空间 | 归属与协议约定 |
| --- | --- | --- |
| 宿主前端 | `/`、`/assets/*`、`/open`、`/nodes`、`/workflows`、`/operations`、`/settings` | 内嵌宿主 SPA，由 `WebShellHosting` 提供服务，含 SPA `GET`/`HEAD` 回退与强 SHA-256 `ETag`。`/open?uri=...` 将 `lazytuihub://...` 资源深链桥接至 SPA。非 SPA 前缀（`/api`、`/api/*`、`/lazytuihub.*`）绝不回退到 `index.html`。 |
| 宿主后端 API | `/api/v1/*`、`/api/v1/events` | 通过 `app.MapGroup("/api")` 挂载的宿主 gRPC JSON Transcoding 服务（`SessionService`、`WorkerService` 与含 26 个 RPC 的 `ControlService`），以及按数据空间与权限隔离的 `/api/v1/events` SSE 实时事件流。强制使用 Proto + Google AIP。 |
| 插件前端 | `/plugins/{pluginId}/{pageId}/*`、`/plugins/{pluginId}/assets/*` | 浏览器 SPA 页面路由 `/plugins/{pluginId}/{pageId}/*`（页面 ID `"assets"` 为保留字，由 `PluginRuntime.ValidateContributions` 拒绝），以及仅对激活插件开放的内嵌静态产物 `/plugins/{pluginId}/assets/*`（停用或缺失一律返回 `404`，绝不回退 SPA）。 |
| 插件后端 API | `/api/plugins/{pluginId}/*` | `PluginEndpoints` 将各激活插件缓冲的 `DataSources` 提交至 `parent.MapGroup("/api/plugins/{pluginId}")`。暴露 HTTP 接口的官方内置插件（`Rss`、`Articles`、`Calendar`、`Games`、`Gallery`、`Audio`；`Core` 仅提供内置工作流节点，不暴露公开 HTTP 端点）统一采用 Proto + Google AIP（`/api/plugins/{pluginId}/v1/*`）及可选 `/media/*` Range／缩略图路由；第三方插件在 `/api/plugins/{pluginId}/*` 下不限制 API 协议格式（REST、RPC、Proto 或自定义 HTTP 均可）。 |

启用 `Access:Enabled=true` 时，[AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) 对所有 `/api/*` 与 `/lazytuihub.*` 路径强制要求 HTTPS（明文 HTTP 返回 `403`）、可插拔 `IAuthProvider` 鉴权（`Authorization: Bearer <token>` 会话、`lthk_*` API 密钥、可信反代 ForwardAuth 头或插件提供方，以及经 `IMediaTicketService` 签发的只读 `GET`/`HEAD` `?ticket=` 媒体票据）、可选 `X-LazyTuiHub-Space` 空间选择与 `Cache-Control: no-store`。未认证访问仅放行 `POST /api/v1/sessions:authenticateUser`（及对应 gRPC 路径 `/api/lazytuihub.access.v1.SessionService/AuthenticateUser`）、`GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus` 以及公开静态／SPA 路径（`WebRouteGuard.IsPublicStaticOrSpaPath`）。`Access:Enabled=false` 时，请求经内置 `local` 认证／权限提供方执行，并同样支持经 `X-LazyTuiHub-Space` 切换本地多数据空间。第三方插件在 `/api/plugins/{pluginId}/*` 下自动继承这套 HTTPS／鉴权网关与仅激活态可访问的 `404` 生命周期，无需自行拼装鉴权管道。

## 契约、Google AIP 采用与官方原文

宿主与全部暴露 HTTP 接口的官方内置插件以 Proto 为唯一手写传输契约来源，声明请求、响应、服务方法及 `google.api.http` 映射。C# 消息类型、OpenAPI、HTTP 客户端和 API 参考文档均由 Proto 派生，不再维护第二份协议定义。生成器不得覆盖手写业务代码，派生产物不手工修改。

按业务意图组织服务方法：语义吻合时使用标准资源方法，发布、同步、工作流执行等复杂操作采用自定义动作（[AIP-136](https://google.aip.dev/136)）。不将业务流程拆成数据库 CRUD 交由客户端拼接，也不按数据模型生成业务或持久化层。

| 主题 | 采用要求与本地适用条件 | 原文 |
| --- | --- | --- |
| 资源 | 用资源及关系表达可命名业务对象，不照搬数据库表；名称和引用遵循统一模式。宿主与官方插件将紧凑 `lazytuihub://<space>/<pluginKey>/<collection>[/<id>]` 资源 URI 对齐复数 AIP-122 集合名；第三方插件在其 `<pluginKey>` 前缀下可使用任意合法 RFC 3986 子路径。 | [121](https://google.aip.dev/121)、[122](https://google.aip.dev/122)、[123](https://google.aip.dev/123) |
| 方法 | 标准方法用于语义吻合的操作；复杂业务意图使用自定义动作及对应请求／响应消息。 | [130](https://google.aip.dev/130)、[136](https://google.aip.dev/136) |
| HTTP 绑定 | 在 `google.api.http` 中声明方法、路径与绑定；按读、写及无状态计算选择动词。JSON 遵循 Protobuf 规范字段名与类型，不混用普通 DTO 编码规则。 | [127](https://google.aip.dev/127)、[136](https://google.aip.dev/136) |
| 字段 | 使用一致命名和准确注释，标注 `REQUIRED`、`OPTIONAL`、`OUTPUT_ONLY`；需区分缺省与显式值时选用合适的 presence 语义。 | [140](https://google.aip.dev/140)、[149](https://google.aip.dev/149)、[203](https://google.aip.dev/203) |
| 文档 | 用英文 Proto 注释描述服务、方法、消息、字段与枚举，说明默认值、副作用、幂等性、错误及带语言标签的围栏示例；使用受支持的 CommonMark，不用标题、表格或原始 HTML。 | [192](https://google.aip.dev/192) |
| 幂等与重试 | 需要去重的命令设计 `request_id` 并在重试时复用；逐操作定义必填与范围。仅对安全请求和可重试错误自动重试，尊重取消与期限。 | [155](https://google.aip.dev/155)、[194](https://google.aip.dev/194) |
| 并发 | 依赖既有状态的修改采用 ETag 前置条件；并发控制与请求去重分别设计。 | [154](https://google.aip.dev/154) |
| 长任务 | 持续执行的工作采用 `google.longrunning.Operation` 与查询端点；C# `Task` 不等于业务长任务，状态须在约定恢复范围内断线可查。 | [151](https://google.aip.dev/151) |
| 错误 | 遵循 `google.rpc.Status`、规范错误码与 `ErrorInfo`；客户端依赖稳定机器可读信息而非解析错误文案。 | [193](https://google.aip.dev/193) |
| 集合查询 | 集合确实需要时采用分页或过滤，不因返回列表而添加无依据的业务限制。 | [158](https://google.aip.dev/158)、[160](https://google.aip.dev/160) |
| 命名与演进 | 遵循 Proto 文件、包、消息和方法命名。保留字段编号语义并按兼容承诺审查变更；实现或文案变化不构成新增 API 版本的理由。 | [180](https://google.aip.dev/180)、[190](https://google.aip.dev/190)、[191](https://google.aip.dev/191) |

保留原文的要求等级（`MUST`、`SHOULD`、`MAY`）、条件与例外，摘要未提及不构成豁免；Google 内部治理与 Cloud/Workspace 专属条款不自动生效。按任务通过 [API 设计 Skill](../skills/api-design/SKILL.md) 导航查阅原文。

[mise.toml](../../mise.toml) 中的 `aip_repository` 和 `aip_revision` 是官方 AIP 基线的唯一配置来源。`mise run setup:aip` 将原文克隆到 Git 与 remark 共同忽略的 `.agents/references/google-aip/`（通用条目为 `aip/general/NNNN.md`，例如 `aip/general/0155.md`）。已有副本仅在来源正确且工作树干净时切换提交并保留本地编辑，重复运行直接复用而不静默追随上游 HEAD。`mise doctor project` 只读核对来源、提交和工作树；升级时显式修改 `aip_revision`、重新准备副本并审校受影响规则，不另建摘录镜像或同步服务。

直接使用 [Google API Linter](https://github.com/googleapis/api-linter)（`mise run check:proto`，执行 `api-linter --set-exit-status`）检查 Proto，启用全部默认规则且不禁用任何规则组或设置示例豁免。`java_package` 遵循 AIP-191，`go_package` 供 `protoc-gen-openapi` 解析，本仓不生成 Java 或 Go 产品代码。未来规则例外须明确记录具体规则、接口与依据。静态检查既不证明满足全部 AIP 条款，也不证明运行时可靠。

## 本地传输、Schema 与前缀规则

- **保持 `.proto` 路径惯用并合成前缀**：所有 `.proto` 保持标准的 `/v1/...` `google.api.http` 绑定，使 Google API Linter 零规则豁免运行。生成阶段由 [.agents/scripts/api.mjs](../scripts/api.mjs) 为宿主服务（`src/LazyTuiHub.Api/Protos/...`）合成 `/api` 前缀、为插件服务（`plugins/*/Api/Protos/...`）合成 `/api/plugins/<PluginId>` 前缀，写入 `src/LazyTuiHub.Api/Generated/openapi.yaml`、NSwag C# 客户端和 `docs/api/`，与运行时 `MapGroup` 前缀严格一致。
- **紧凑 RFC 3986 资源 URI 与前缀锁定**：规范 ACL 与资源 URI（[ResourceUri](../../src/LazyTuiHub.Framework/Access/ResourceUri.cs)）采用 `lazytuihub://<space>[/<pluginKey>[/<subpath...>]]` 与 `lazytuihub://core/...`（`<= 2048` 字节可见 ASCII、DNS 标签 `<space>`、无损省略 `"lazytuihub.plugin."` 的 `<pluginKey>`、规范百分号编码；存储的 ACL URI 禁止 `?query`/`#fragment`，可选 `?node=` 与视图提示 `?query` 仅属于 DeepLink 层）。`PluginRuntime.ValidateContributions` 强制校验插件声明的页面、目录浏览权限与工作流节点 `DataAccess` 仅能指向自身插件前缀。官方插件将 `<subpath...>` 对齐复数 AIP-122 集合（`items`、`works`、`games`、`feeds`、`articles`、`calendars`、`origins`、`connections`），第三方插件则可自由使用任意合法 RFC 3986 子路径。
- **Scalar 非递归 Schema 规则**：`@scalar/openapi-to-markdown` 限制 Schema 展开深度，[api-docs.mjs](../scripts/api-docs.mjs) 在检测到截断时直接失败。避免使用 `google.protobuf.Struct` 和 `google.protobuf.Value`（其自递归 Schema 会触发截断）；不透明插件设置或任意工作流／能力负载使用 UTF-8 JSON `string` 字段（如 `settings_json`、`payload_json`）或 `bytes`。
- **Proto3 规范 JSON 默认值省略**：`Microsoft.AspNetCore.Grpc.JsonTranscoding` 遵循 Proto3 规范 JSON 编码，默认标量及空容器（`false`、`0`、`""`、`[]`、`{}`）在线路上被省略。TypeScript 及 HTTP 客户端必须显式补全缺省默认值，不能假设普通 DTO 式的零值输出。
- **ASP.NET Core `google.rpc.Status` 表示**：ASP.NET Core JSON transcoding 直接以 `google.rpc.Status` 及 `ErrorInfo` 详情作为 HTTP JSON 响应体，与 AIP-193 外层 `{"error": ...}` 封装和 HTTP 状态码字段存在已知差异。[ApiErrors](../../src/LazyTuiHub.Api.Hosting/ApiErrors.cs) 将领域与管道异常统一映射为规范 gRPC 错误码与 `ErrorInfo` 原因，客户端应检查状态码与 `ErrorInfo` 而非解析文案。

## 生成链路与 API 参考文档

| 环节 | 工具与边界 |
| --- | --- |
| 契约检查 | `api-linter --set-exit-status` 直接读取 Proto；C# 接口与 OpenAPI 不能替代该输入。 |
| C# 消息与服务基类 | `protoc` 与 `Grpc.Tools` 在 .NET 构建时生成到 `obj/`（不入库）。 |
| HTTP 服务端入口 | [Microsoft.AspNetCore.Grpc.JsonTranscoding](https://learn.microsoft.com/en-us/aspnet/core/grpc/json-transcoding?view=aspnetcore-10.0) 在同一进程内完成 HTTP/1.1、HTTP/2、参数绑定与 JSON 编解码，无需 MVC Controller 或独立转码网关。（`Microsoft.AspNetCore.Grpc.Swagger` 已弃用且无直接替代品；见[官方弃用说明](https://learn.microsoft.com/en-us/aspnet/core/grpc/json-transcoding-openapi?view=aspnetcore-10.0)。） |
| OpenAPI | 使用 `google/gnostic` 的 `protoc-gen-openapi` 派生 `src/LazyTuiHub.Api/Generated/openapi.yaml`，并由 `api.mjs` 合成路径前缀。 |
| C# HTTP 客户端与绑定 | `Grpc.Tools` 默认客户端使用 gRPC 而非 HTTP/JSON，因此通过 `NSwag`（固定于 `dotnet-tools.json`，运行时取自 `global.json`）基于派生 OpenAPI 生成 HTTP 客户端。对在 `Frontend/http-client.json` 声明了 `requestInterface` 的一元服务，`api-bindings.mjs` 在 `Frontend/Generated` 生成请求对象重载与客户端，并在 `Api/Generated` 生成共享资源名解析器与转发 gRPC 端点（经 `MapGrpcService` 注册）。相对路径加 `./` 前缀避免 `.NET` 将自定义方法冒号解析为 URI scheme；NSwag 实例 partial 回调可按依据局部豁免 CA1822 而不修改全局规则。 |
| API 参考文档 | `@scalar/openapi-to-markdown` 将派生 OpenAPI 渲染为 `docs/api/` 英文 Markdown，嵌套消息采用页面链接，仅在渲染器输入副本注入固定占位日期以保持确定性。 |
| 业务逻辑 | 业务规则、权限、事务与工作流全部在 C# 中手写。 |

`docs/api/` 全部由工具生成英文 Markdown，明确豁免双语命名与配对，其他 Markdown 检查与 1 MiB 文件上限继续生效。生成任务接管整个目录（含[索引](../../docs/api/index.md)）并清理过期页面，检测到渲染截断即失败；网页渲染与部署不属于此范围。

工具由 `mise` 统一管理（Go、`protoc`、`api-linter`、`protoc-gen-openapi` 固定于 `mise.toml`；`NSwag` 位于 `dotnet-tools.json`；`@scalar/openapi-to-markdown` 位于 `package.json`；运行时与编译依赖走 NuGet）。修改 Proto 后运行：

```sh
mise -E development run generate:api
mise run check:api
mise -E development run demo:api
```

`mise run check:generated` 在临时目录重新生成并比对内容与文件清单，不改写被检文件，拒绝手工改动、缺失、多余或过期产物；`mise run check:api` 聚合 `check:proto` 与 `check:generated` 并纳入 `mise run check`。`mise -E development run demo:api` 对比 `Rss` 插件 [RssService](../../docs/api/operations/RssService_GetFeed.md)（`/api/plugins/lazytuihub.plugin.tuihub.rss/v1/feeds`）的进程内直调（`IRssApi`）与生成客户端（`RssHttpClient`）HTTP 返回。生成 C# 遵循 [C# lint 边界](2026-11-15-csharp-lint.zh.md)：不手工修整生成风格、编译须通过、入库生成文件受 1 MiB 限制。

## 调用与业务边界

```text
进程内客户端 -> 本地适配 ----------------------> C# 应用服务
公网 HTTP   -> 自动 HTTP 端点 -> 薄服务实现 ----> C# 应用服务
SSE / 未来 WebSocket -> 独立适配 --------------> C# 应用服务
```

进程内调用直接进入 C# 应用服务，不经回环 HTTP、JSON 序列化或模拟 gRPC 上下文。远程入口仅适配传输并转发取消令牌至同一应用服务。传输无关的 C# 应用接口（如 `IRssApi`、`IArticleApi`、`ICalendarApi`）连接本地服务与生成 HTTP 客户端；仅在实际重复足以证明价值时评估定制接口生成，不预先建设通用 RPC 框架。

应用服务可复用生成的 Proto 消息，按真实需要独立建模领域对象。业务校验、资源名解析（例如在发出 HTTP 前拒绝空的 `feeds/`）、授权与幂等均在共享路径执行，本地调用不依赖 HTTP 绑定维持业务不变式。统一 API 共享业务操作与结果而不抹去网络差异：远程适配必须区分业务拒绝、通信失败与写操作结果未知，超时或断线绝不能当作服务端未执行的证据。

## 公网可靠性

以下已采用约束在对应业务或公网场景引入时落实并直接验证（不能凭静态检查通过或无状态接口推断已满足）：

- **请求标识（[AIP-155](https://google.aip.dev/155)）**：需要去重的命令提供 `request_id`，同一业务意图重试复用标识，新意图使用新标识；标识属于请求而非资源，是否必填逐操作决定。
- **幂等执行**：在明确的调用身份／租户、操作与 `request_id` 范围内去重并校验业务参数，防止不同意图被误判为重试。成功重复请求返回既有结果或契约允许的等价结果；长任务重试返回同一操作对象。保存期与处理中响应按具体能力约定。
- **提交一致性**：共享数据库时原子提交去重记录与业务写入；涉及文件、外部 API 等事务外副作用时按业务设计幂等与恢复，仅靠 UUID 或内存响应缓存不构成恰好执行一次的保证。
- **重试与取消（[AIP-194](https://google.aip.dev/194)）**：仅对语义安全的操作与可重试错误类别自动重试，配置退避、抖动与总预算；尊重用户取消与截止时间，向服务端传播取消但不承诺回滚已提交结果。
- **长时间运行操作（[AIP-151](https://google.aip.dev/151)）**：耗时操作使用 `google.longrunning.Operation` 及查询端点，不要求单条连接维持至结束，并按约定断线／重启恢复范围持久化状态（仅靠内存 `Task` 不足）。
- **并发与错误（[AIP-154](https://google.aip.dev/154)、[AIP-193](https://google.aip.dev/193)）**：基于既有状态的并发修改使用 ETag 前置条件（与去重分别设计），错误处理依赖结构化状态码与 `ErrorInfo`。
- **类型与运行时验证**：引入新字段形态（presence、枚举、64 位整数、时间戳、`Any`）、错误或写命令时，直接核对派生 OpenAPI 类型、线上 JSON 编码、取消传播、重复重试、参数冲突与恢复行为。

## 推送事件与 WebSocket 边界

| 能力 | 官方 JSON transcoding 支持情况 |
| --- | --- |
| 普通一元请求与响应 | 支持。 |
| 服务端流式响应 | 支持，采用逐行 JSON 的 HTTP 响应流。 |
| 客户端流式请求 | 不支持。 |
| 双向流式调用 | 不支持。 |
| 自动生成 WebSocket 端点与客户端 | 不支持。 |

宿主与插件的实时 UI 通知采用独立的 Server-Sent Events（SSE）端点 `GET /api/v1/events`（`WebEventBroadcaster`），在同一 `/api/*` 鉴权边界下投递带 `pluginId` 的 JSON 事件信封。启用 `Access:Enabled=true` 时，插件事件仅投递给正在查看同一目标数据空间且拥有空间管理权或 `lazytuihub://<space>/<pluginKey>` 插件读授权的订阅连接，宿主运维事件要求操作写权限，`access.changed` 通知仅发 `null` 载荷作为缓存失效提示而不泄露用户名、设备或 URI。Proto 的 `stream` 声明不等于选择 WebSocket 传输，[AIP-127](https://google.aip.dev/127) 也将双向流排除在常规 HTTP 映射要求之外。

未来需要实时双向流或工作节点通道时，可继续在 Proto 声明事件消息并独立实现复用 C# 应用服务的 WebSocket 适配层。重连、订阅、确认、顺序与游标／补发按真实需求约定；若推送用于任务进度通知，断线重连后仍以查询端点作为恢复权威。
