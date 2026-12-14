---
status: proposed
category: architecture
---
# MVP 账户服务、可信身份与访问控制

[English](2026-11-19-mvp-account-identity.en.md) | 中文

## 有效契约与边界

固定主节点的账户服务独占用户凭据、签发密钥、会话、账户归属与分层 URI 授权。进程内调用、Web UI、CLI、插件与远程请求执行完全相同的鉴权规则；同进程、回环地址或中继均不隐含权限（[多节点协调](2026-11-19-mvp-coordination.zh.md) · [API 传输与路由](2026-12-13-api-transport-and-routing.zh.md)）。

### 调用方身份与传输边界

| 调用模式 | 接收方核验内容 | 示例 |
| --- | --- | --- |
| 客户端 -> 本地或远程服务端 | 用户会话、目标服务、满足新鲜度要求的 URI 权限与账户归属（无需设备入网）。 | 用户直接从节点 C 阅读自己的文章。 |
| 服务端以设备身份 -> 远程服务端 | 设备凭据、有效注册、允许操作；领取任务另核对指派目标与尝试 ID。 | 工作节点 B 向主节点报告资源并回传结果。 |
| 服务端代用户 -> 远程服务端 | 设备身份 + 绑定该设备的用户委托授权 + 目标操作（审计同时记录用户与设备）。 | 工作节点 B 执行指派步骤，在 C 上读取用户文章。 |

- **第一方会话（已实现）**：主节点首次初始化时从部署配置原子提交初始管理员与管理授权，密码经 ASP.NET Core Identity 处理（IdentityV3 PBKDF2-HMAC-SHA512，128 位随机盐、256 位派生密钥、100,000 次迭代）；不提供自助注册接口。客户端经 HTTPS 调用 `POST /api/v1/sessions:authenticateUser` 登录、`GET /api/v1/sessions:inspectSession` 查验状态（绝不返回凭据）、`POST /api/v1/sessions:revokeSession` 注销（[Proto](../../src/LazyTuiHub.Api/Protos/lazytuihub/access/v1/session_service.proto) · [SessionEndpoint](../../src/LazyTuiHub/Access/SessionEndpoint.cs)）。
- **网关鉴权边界（`Access:Enabled=true`）**：[AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) 对所有 `/api/*` 与 `/lazytuihub.*` 路径强制要求 HTTPS（明文 HTTP 返回 `403`）、`Authorization: Bearer <token>`（服务端仅存令牌摘要，默认 8 小时 `Access:SessionLifetime`）、可选 `X-LazyTuiHub-Account` 切换共享账户并设置 `Cache-Control: no-store`。面向无法附加 `Authorization` 请求头的原生浏览器 `<img>` 与 `<audio>` Range 请求，`AccessHosting` 同时支持经 `IMediaTicketService`（[MediaTicketService](../../src/LazyTuiHub/Access/MediaTicketService.cs)）签发的短生命周期 DataProtection `?ticket=` 票据：票据仅限 `GET`/`HEAD`、绑定精确请求路径与单一规范只读 URI，并在每次请求时通过 `AccountAuthority.AuthenticateMediaTicket` 实时核验数据库授权，确保撤权后旧票据立即失效。未认证访问仅放行 `POST /api/v1/sessions:authenticateUser`（及对应 gRPC 路径）、`GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus` 与公开静态／SPA 资产（`WebRouteGuard.IsPublicStaticOrSpaPath`）。
- **UI 与宿主权限集成**：宿主启动引导（`GET /api/v1/workspace:bootstrap`）返回会话与 URI 授权；`/settings/account` 经 `ControlService`（`InspectAccess`、`AddAccessUser`、`AssignDeviceOwner`、`ConfigureAccessGrant`）调用 `AccountAuthority`，在完全一致的 `core/system/users`、`core/system/devices`、`core/accounts/<account>/grants` 与 `core/devices/<device>/grants` 校验下提供用户创建、设备归属指派与对外 URI 授权管理。`DeclaredPage.RequiredReadResource` 控制导航可见性，`PluginRegistration.FilesystemBrowsePermissions` 与系统操作写权限共同授权 `/api/v1/filesystem:browse`。隐藏 UI 绝不替代服务端鉴权；断线重连仅查验会话，不重放结果未知的写操作。

### 分层 URI ACL 与插件数据隔离

- **URI 方案**：`lazytuihub://<plugin>/accounts/<account>/<collection>/<id>` 以加载时锁定的插件 ID 为命名空间；共享管理位于 `core/accounts/<account>/grants` 与 `core/devices/<device>/grants`，设备作业提交位于 `core/devices/<device>/jobs`。授权按完整规范 URI 段匹配，`read` 与 `write` 独立（支持只写作业端点；写被拒时仅当有读权限才可透露对象存在）。
- **归属与执行**：个人账户所有者默认读写自身业务数据；其他主体（含查看他人数据的系统管理员）必须持有显式授权。插件在单对象查询、列表、FTS5 搜索、分页游标与唯一键中统一落实账户与 URI 可见性（[RssStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssStore.cs) · [ArticleStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs)）。跨插件流转（RSS -> Articles）沿用已验证主体与授权范围。
- **现行多节点范围**：协调器在计划与派发前校验 URI 授权并通过配置节点凭据转发账户范围；工作节点按该账户范围与本地操作声明执行（[AccessTests](../../tests/LazyTuiHub.Tests/AccessTests.cs)）。账户模式下 RSS 暂由显式刷新驱动，直至定时任务可持久化验证主体。

## 关键设计取舍

- **先落第一方会话，再按需引入 OAuth／Kerberos**：直接 HTTPS 密码登录让无头 CLI 与 Web UI 无需浏览器回调或 Kerberos KDC 即可首次使用；后续需要外部 IdP 或 RFC 8628 跨终端确认时，可由 OpenIddict 挂接同一账户服务提供标准端点。
- **独立生命周期与零信任负载**：用户会话、设备凭据与用户委托分开存储并设独立过期时间；任务负载绝不携带用户会话令牌。
- **工作节点允许缓存与全局撤销序号（目标设计）**：主节点维护实例 ID 与单调递增的全局 `revocation_sequence`，任何缩权变更（注销会话、停用设备、收回授权）在同一事务递增序号。工作节点按凭据、账户、目标服务、URI／范围与模式缓存允许结果，遇旧序号拒绝并重查，重连或主节点实例变化时清缓存（受条目 TTL 约束；主节点不可达且无有效缓存时拒绝放行）。
- **管理员审批设备入网与证书绑定委托（目标设计）**：工作节点本地生成 ECDSA P-256 私钥并提交 PKCS#10 CSR，主节点返回领取凭据与配对码供管理员审批（基于 `.NET CertificateRequest` 与 mTLS 客户端证书，支持幂等重取）。用户委托按 RFC 8705 `cnf.x5t#S256` 将独立令牌绑定到设备证书，求用户权限与委托范围交集：撤销委托保留设备自身作业能力，停用设备或轮换密钥立即令旧委托失效。

## 开放项与目标范围

独立的 OpenIddict 7.9.0 双监听实验已验证 PKCE 授权码、撤销、管理员 CSR 审批、幂等领取、mTLS 与证书绑定令牌（使用程序化同意；无回调无头设备的 PKI 校验扩展点仍需专门验证）。剩余目标与验收范围：
- 客户端会话、设备私钥与主节点签发密钥的平台凭据托管与备份策略。
- 管理员审批 CSR 入网、独立 mTLS 工作节点监听、证书轮换及 RFC 8705 用户委托（含设备独立调用与代用户审计区分）。
- 工作节点允许缓存与心跳撤销序号传播、重连重建缓存，以及有效范围内翻页不重复请求主节点鉴权。
- 用户／权限组与持久化执行主体的定时任务。
- 完整验收单 SQLite 内双账户对 URL、幂等键、搜索、分页与设备作业授权的严格隔离。
