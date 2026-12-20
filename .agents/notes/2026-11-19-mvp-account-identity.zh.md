---
status: proposed
category: architecture
---
# MVP 账户服务、可信身份与访问控制

[English](2026-11-19-mvp-account-identity.en.md) | 中文

## 有效契约与边界

固定主节点托管**薄身份内核**，将数据空间（`_sys_access_spaces`）与登录主体（`_sys_access_principals`）按 `M:N` 关系解耦，并通过可插拔的 **AuthN（`IAuthProvider`）** 与 **AuthZ（`IPermissionProvider`）** SPI 提供扩展点（[LazyTuiHub.Sdk/Access](../../src/LazyTuiHub.Sdk/Access/)）。业务插件完全不感知认证方式、角色或用户组，仅通过宿主签发的极薄、不可伪造的**对象能力 `ResourceNode`** 句柄（`PluginRegistration.SpaceNode` 对应 `//{space}/<pluginKey>`，`PluginRegistration.GlobalNode` 对应 `//core/plugins/<pluginKey>`）按需懒派生任意深度子节点（`.Child(...)`），直接在节点上执行校验（`Allows`/`Require`/`ReadScope`），并通过 `InitiateAuthorizationAsync` / `IAuthorizationFlowService` 将授权流程异步委托给当前权限提供方。进程内调用、Web UI、CLI、插件与远程请求执行完全相同的鉴权规则；同进程、回环地址或中继均不隐含权限（[多节点协调](2026-11-19-mvp-coordination.zh.md) · [API 传输与路由](2026-12-19-api-transport-and-routing.zh.md)）。

### 薄身份内核与可插拔 AuthN / AuthZ

| 层级 | 职责与内置实现 | 扩展边界 |
| --- | --- | --- |
| 薄身份内核 | 维护主体名录（`_sys_access_principals`）、隔离数据空间（`_sys_access_spaces`，保留 `"local"` 为一等空间 ID，从 `Access:Enabled=false` 升级到 `Access:Enabled=true` 零业务表迁移）、策略规则（`_sys_access_policy_rules`）、异步授权流程记录（`_sys_access_auth_flows`）、会话、API 密钥（`_sys_access_api_keys`）与设备归属（[IdentityStore](../../src/LazyTuiHub/Access/IdentityStore.cs) · [AccountAuthority](../../src/LazyTuiHub/Access/AccountAuthority.cs)）。内核不硬编码用户组表。 | 插件绝不直写 `_sys_access_*` 表；`M:N` 主体与数据空间模型在本地多空间与多用户认证模式下完全一致。 |
| AuthN（`IAuthProvider`） | 按序评估 `AccessRequestEnvironment`（`Abstain`、`Deny`、`Authenticated`）并声明 `ClientAuthDescriptor`（`none` / `form` / `redirect`）：内置 `local`（`LocalAuthProvider`）、`forward-auth`（`ForwardAuthProvider`，强制要求 `Access:ForwardAuth:TrustedProxies` CIDR 和／或经 `X-LazyTuiHub-Proxy-Secret` 校验的 `SharedSecret`，拒绝不可信来源伪造 `Remote-User` 并返回 `403`，透传 `Remote-Groups`）、`session`（`FirstPartySessionAuthProvider`，ASP.NET Core IdentityV3 PBKDF2-HMAC-SHA512，初始管理员原子承接未认领的 `"local"` 空间）与 `api-key`（`ApiKeyAuthProvider`，`lthk_*` Bearer 令牌，带 `MaxMode` 上限与可选 `PinnedSpace`）。 | 冷启动插件通过 `PluginRegistration.AuthProviders` 注册自定义 `IAuthProvider`；若配置了 `Access:RequiredAuthProviders` 且任意必需提供方缺失或未激活，启动期 Fail-Closed 抛出 `OptionsValidationException`。 |
| AuthZ（`IPermissionProvider`） | 单一激活策略编译器与异步授权流程承接方，将 `AuthenticatedSubject` + 目标 `Space` + `AccessRequestEnvironment` 编译为 `UriGrant` 规则集（`Allow` / `Deny`）、`AccessibleSpace` 列表，并驱动 `AuthorizationFlowRecord` 状态流转（`Pending`/`Approved`/`Denied`/`Cancelled`/`Expired`）：内置 `local`（`LocalPermissionProvider`）、`strict-isolation`（`StrictIsolationPermissionProvider`）、`direct-grant`（`DirectGrantPermissionProvider`，`Access:Enabled=true` 默认，发起人具备控制权时即时生效，否则持久化 `Pending` 审批单）与 `group-policy`（`GroupPolicyPermissionProvider`，合并上游 `subject.Groups`、`Access:Groups:*` 配置与 `'group'` 策略规则）。 | 冷启动插件通过 `PluginRegistration.PermissionProviders` 注册自定义 `IPermissionProvider`，由 `Access:PermissionProvider` 显式选定；配置目标缺失或未激活时启动期 Fail-Closed 抛出 `OptionsValidationException`。 |

- **网关鉴权边界（[AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs)）**：
  - `Access:Enabled=false` 时，请求无需 TLS 或 Bearer 头即进入 `local` 认证／权限提供方，同时支持通过 `X-LazyTuiHub-Space` 在用户创建的多个本地数据空间（默认 `"local"`）间无损切换。
  - `Access:Enabled=true` 时，`AccessHosting` 强制要求 HTTPS（明文返回 `403`）、`Cache-Control: no-store` 以及 `IAuthProvider` 链验证（默认 8 小时 `Access:SessionLifetime` 的 Bearer 会话、`lthk_*` 限权 API 密钥、可信反代 ForwardAuth 请求头或插件提供方），并支持可选 `X-LazyTuiHub-Space`。未认证访问仅放行 `POST /api/v1/sessions:authenticateUser`（及 gRPC 路径）、`GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus`（返回 `ClientAuthDescriptor`）与公开静态／SPA 资产（`WebRouteGuard.IsPublicStaticOrSpaPath`）。
  - 在两种模式下，`AccessHosting` 均在响应尚未开始时统一捕获下游处理器（含 Minimal API 插件端点）抛出的 `AccessRequiredException`（`401`）与 `AccessDeniedException`（`403`）。
  - 面向无法附加 `Authorization` 请求头的原生浏览器 `<img>` 与 `<audio>` Range 请求，`AccessHosting` 同时接受经 `IMediaTicketService`（[MediaTicketService](../../src/LazyTuiHub/Access/MediaTicketService.cs)）签发的短生命周期 DataProtection `?ticket=` 票据：票据仅限 `GET`/`HEAD`、绑定精确请求路径、目标空间与单一规范只读 URI，按需携带上游 `Groups` 并在每次请求时重新调用当前激活的 `IPermissionProvider` 核验（`AccountAuthority.AuthenticateMediaTicket`），确保撤权或新增 `Deny` 规则后旧票据立即失效。
- **UI、异步授权流程与宿主权限集成**：宿主启动引导（`GET /api/v1/workspace:bootstrap`）返回会话身份（`principalId`、`displayName`、`authProvider`、`maxMode`、`space`、`managesSpace`、`canCreateSpaces`）、编译后 URI 授权、供标签页级空间切换器使用的 `accessibleSpaces` 以及前端一次性编译为 Segment Trie 的 `resourceLinks`。`/settings/account` 经 `ControlService` 在 `core/system/{users,spaces,devices,operations,filesystem}` 与空间／设备 `Manage` 校验下管理数据空间（`AddWorkspaceSpace`）、密码用户（`AddAccessUser`）、限权 API 密钥（`IssueAccessApiKey` / `RevokeAccessApiKey`）、设备归属（`AssignDeviceOwner`）以及用户或组级 Allow／Deny URI 授权（`ConfigureAccessGrant`，动态列出活跃插件，不硬编码官方插件预设）。框架托管资源遵循「谁声明谁负责」：插件页面可见性校验 `lazytuihub://<space>/core/pages/<pluginKey>/<pageId>`（`Read`），`/api/v1/filesystem:browse` 直接校验 `lazytuihub://core/system/filesystem`（`Read`）与可选 `Access:AllowedBrowseRoots`；缺权场景统一委托异步授权流程（`InitiateAuthorizationFlow` / `QueryAuthorizationFlows` / `ResolveAuthorizationFlow`），前端插件通过 `context.access.{allows,initiateAuthorization}` 接入并由业务页自管展示。隐藏 UI 绝不替代服务端鉴权。

### 极薄 `ResourceNode` 资源树、紧凑 RFC 3986 URI ACL、Segment Trie DeepLink 与反射诊断

- **紧凑 RFC 3986 规范 URI 与 2×2 锚点骨架（[ResourceUri](../../src/LazyTuiHub.Sdk/Resources/ResourceUri.cs) · [ResourceNode](../../src/LazyTuiHub.Sdk/Resources/ResourceNode.cs)）**：
  - 空间内业务数据采用 `lazytuihub://<space>/<pluginKey>[/<subpath...>]`，空间内框架托管资源（如页面入口）采用 `lazytuihub://<space>/core/<subpath...>`（`lazytuihub://<space>/core/pages/<pluginKey>/<pageId>`）：`<space>` 为 RFC 1034 DNS 标签（`1..63` 字符 `^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$`，保留 `"core"` 与 `"system"`），`<pluginKey>` 无损省略固定的 `"lazytuihub.plugin."` 前缀（要求至少两段小写点分标签，因此 `"core"` 永不冲突）。全局框架控制位于 `lazytuihub://core/devices/<device>[/jobs]` 与 `lazytuihub://core/system/<area>`，全局跨空间插件资源锚定在 `lazytuihub://core/plugins/<pluginKey>[/<subpath...>]`。
  - **对象能力单树 `ResourceNode`**：构造 `internal` 不可伪造；插件仅持有宿主签发的 `PluginRegistration.SpaceNode` 与 `PluginRegistration.GlobalNode`（或由其他插件经业务接口传递的子节点句柄），通过 `.Child(...)` 懒派生任意深度子路径并在使用时动态解析 `<space>`。`ResourceNode.Parent` 返回只读 `IResourceNodeInfo` 视图，防止子节点持有者向下强转或借 `Parent` 逃逸到未授权兄弟子树。
  - **严格 RFC 3986 规范化与跨 OS 深链预算**：规范 ACL URI 拒绝超过 `2048` 字节的可见 ASCII、拒绝 `?query` 与 `#fragment`、拒绝 authority 中的 `@` 与 `:port`、拒绝 `%2F`/`%2f`、`.`/`..`、空段与非规范百分号编码（严格对齐 `Uri.EscapeDataString` 非保留字符往返）。可选 DeepLink 参数——含未来多主节点区分（`?node=<primary>`）与视图提示（`?date=YYYY-MM-DD`）——仅存于 RFC 3986 `?query` 并经 `ResourceUri.ParseDeepLink` 解析（绝不用 `userinfo@`），不污染落库与鉴权 URI。
  - **三大按 URI 反向映射（O(1) 页面双射、O(depth) Segment Trie、冷路径反射 Debug）**：`lazytuihub://<space>/core/pages/<pluginKey>/<pageId>` 与 `/plugins/<pluginId>/<pageId>` 构成 `O(1)` 双射；插件通过 `ResourceNode`（或面向解耦跨插件视图的 `DeclaredResourceLink.ForPattern`）声明 `DeclaredResourceLink`，启动期与前端引导期一次性编译为 Segment Trie（[ResourceLinkTrie](../../src/LazyTuiHub.Plugins/ResourceLinkTrie.cs) 与 `deepLinks.ts`），实现 `O(depth)` 查找（`字面量 > {param} > {*rest}`）；冷路径开发者诊断（`GET /api/v1/resources:inspectResource` 与 `resources inspect` CLI 能力，[ResourceDebugInspector](../../src/LazyTuiHub.Plugins/ResourceDebugInspector.cs)）通过反射扫描活跃插件单例与程序集持有的 `ResourceNode`，输出最近归属节点、有效 `AccessMode`、命中规则、DeepLink 路径与相关能力分组，对热路径零开销。
  - `AccessMode` 标志位（`None`、`Read`、`Write`、`Manage`、`ReadWrite`、`All`）遵循确定性的**显式拒绝优先 + 凭据上限**公式：`effective = (allowed & ~denied) & MaxMode`。`ResourceAccess.Require` / `ResourceNode.Require` 统一抛出 `AccessDeniedException`（`403`），单对象 `Get` 入口通过显式 `Allows(AccessMode.Read)` 返回 `404` 避免存在性泄露。移除硬编码归属后门——空间管理权表现为空间根 `All` 授权（`ManagesSpace` 等价于 `Allows(SpaceRoot(Space), AccessMode.Manage)`）。
- **对称集合范围执行（[CollectionReadScope](../../src/LazyTuiHub.Sdk/Resources/CollectionReadScope.cs)）**：插件通过 `node.ReadScope()`（支持任意嵌套深度）将编译后的 `AccessPrincipal` 规则转换为 `$allowed` 与 `$excluded` 集合，并在全部官方存储的单对象查询（读被拒返回 `404` 不泄露存在性）、列表、FTS5 搜索（[SqliteFtsIndex](../../src/LazyTuiHub.Sdk/Sqlite/SqliteFtsIndex.cs)）、SSE 广播（[WebEventBroadcaster](../../src/LazyTuiHub.Web/Events/WebEventBroadcaster.cs)）、分页游标与唯一键中一致落地（[RssStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssStore.cs) · [ArticleStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs) · [CalendarStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Backend/Storage/CalendarStore.cs) · [GameLibrary](../../plugins/LazyTuiHub.Plugin.TuiHub.Games/Backend/GameLibrary.cs) · [GalleryStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Gallery/Backend/Storage/GalleryStore.cs) · [AudioStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Audio/Backend/Storage/AudioStore.cs)）。跨插件流转沿用已验证主体与编译授权。
- **多节点调用方边界**：人类用户的 AuthN 与 AuthZ 严格终止于固定主节点。协调器在规划与派发前校验 URI 权限（可重复操作校验 `core/devices/<device>/jobs`，归属绑定写入校验业务 `DataAccess` URI）并经集群节点凭据透传 `X-LazyTuiHub-Space`；工作节点无需持有用户表或同步启用 `Access:Enabled=true`（[AccessTests](../../tests/LazyTuiHub.Tests/AccessTests.cs)）。账户模式下 RSS 暂由显式刷新驱动，直至定时任务可持久化验证主体。

## 关键设计取舍

- **薄内核 + 可插拔 SPI 优于硬编码 RBAC／用户组表**：宿主表结构保持精简（`principals`、`spaces`、`policy_rules`），既避免把框架锁死在单一角色模型中，又能无缝支持严格隔离、直接共享、组策略（`Remote-Groups` / `Access:Groups`）及冷启动插件级 AuthN／AuthZ 扩展，且无需改动任何业务插件。
- **一等 `"local"` 空间与 `M:N` 解耦**：本地模式复用同一 `spaces` 表，使单人用户可即时拆分多个逻辑空间（如 `"local"`、`"archive"`、`"shared-family"`），并在未来开启 `Access:Enabled=true` 时零业务数据迁移、零 ID 冲突。
- **紧凑空间根 URI + DeepLink `?query` + `Allow`/`Deny` + `MaxMode`**：将 `<space>` 直接放入 URI authority（`lazytuihub://<space>/<pluginKey>/...`），既把跨 OS 深链长度严格压在 `<= 2048` 字节以内，又支持单条规则共享整座空间与子树 `Deny` 精细挖洞、不限制第三方子路径、以 `?node=` 预留未来多主节点区分且不污染 ACL URI，同时用 `MaxMode` 与可选 `PinnedSpace` 约束 `lthk_*` API 密钥。
- **启动期 Fail-Closed 与反代安全边界**：启用 `Access:ForwardAuth:Enabled=true` 却未配置 `TrustedProxies` 或 `SharedSecret`，或配置的 `Access:PermissionProvider`／`Access:RequiredAuthProviders` 缺失或未激活时，宿主直接抛出 `OptionsValidationException` 终止启动，绝不静默降级为更宽松策略。
- **独立生命周期与零信任负载**：用户会话、API 密钥、媒体票据、设备凭据与未来用户委托分开存储并设独立过期时间；任务负载绝不携带用户会话令牌。
- **工作节点允许缓存、CSR 入网与 mTLS 委托（目标设计）**：主节点维护实例 ID 与在缩权变更时原子递增的 `revocation_sequence`。目标设备入网基于本地生成的 ECDSA P-256 密钥、PKCS#10 CSR、管理员审批的 `.NET CertificateRequest` mTLS 客户端证书以及 RFC 8705 `cnf.x5t#S256` 证书绑定用户委托。

## 开放项与目标范围

独立的 OpenIddict 7.9.0 双监听实验已验证 PKCE 授权码、撤销、管理员 CSR 审批、幂等领取、mTLS 与证书绑定令牌（使用程序化同意；无回调无头设备的 PKI 校验扩展点仍需专门验证）。剩余目标与验收范围：
- 客户端会话、API 密钥、设备私钥与主节点签发密钥的平台凭据托管与备份策略。
- 管理员审批 CSR 入网、独立 mTLS 工作节点监听、证书轮换及 RFC 8705 用户委托（含设备独立调用与代用户审计区分）。
- 工作节点允许缓存与心跳撤销序号传播、重连重建缓存，以及有效范围内翻页不重复请求主节点鉴权。
- 第一方 OIDC／OAuth2 `IAuthProvider` 插件（例如基于 OpenIddict）与持久化执行主体的定时任务。
- 维持“人类 AuthN／AuthZ 严格终止于各自 Primary”的架构不变量，确保未来若扩展单工作节点对接多主节点时，变更可完整收敛在宿主 `Execution/` 的配对账本与本地资源自治策略中，不向工作节点泄漏外部账户体系。
