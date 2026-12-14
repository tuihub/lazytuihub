---
status: proposed
category: architecture
---
# MVP account service, trusted identities, and access control

English | [中文](2026-11-19-mvp-account-identity.zh.md)

## Effective contract and boundaries

The fixed primary's account service owns user credentials, issuance keys, sessions, account ownership, and hierarchical URI grants. In-process calls, Web UI, CLI, plugins, and remote requests enforce the exact same authorization checks; shared processes, loopback addresses, or relays never convey implicit authority ([coordination](2026-11-19-mvp-coordination.en.md) · [API transport and routing](2026-12-13-api-transport-and-routing.en.md)).

### Caller identities and transport boundary

| Call pattern | Verified authority | Example |
| --- | --- | --- |
| Client -> local or remote server | User session, target service, fresh URI permission, and account ownership (no device enrollment needed). | User reads articles directly from node C. |
| Server -> remote server (as device) | Device credential, active registration, permitted operation, and (for claims) assigned target + attempt. | Worker B reports resources and submits receipts to primary. |
| Server acting for user -> remote server | Device identity + user delegation grant bound to that device + target operation (audit records both user and device). | Worker B reads user's articles on C for an assigned step. |

- **First-party sessions (implemented)**: Initial admin username/secret from deployment config commits atomically once with admin grants through ASP.NET Core Identity (IdentityV3 PBKDF2-HMAC-SHA512, 128-bit salt, 256-bit key, 100,000 iterations); no self-registration endpoint exists. Clients sign in over HTTPS via `POST /api/v1/sessions:authenticateUser`, inspect state via `GET /api/v1/sessions:inspectSession` (never returning secrets), and sign out via `POST /api/v1/sessions:revokeSession` ([proto](../../src/LazyTuiHub.Api/Protos/lazytuihub/access/v1/session_service.proto) · [SessionEndpoint](../../src/LazyTuiHub/Access/SessionEndpoint.cs)).
- **Gateway auth boundary (`Access:Enabled=true`)**: [AccessHosting](../../src/LazyTuiHub/Access/AccessHosting.cs) enforces HTTPS (`403` on plain HTTP), `Authorization: Bearer <token>` (storing only token digests; 8-hour default `Access:SessionLifetime`), optional `X-LazyTuiHub-Account` for shared account selection, and `Cache-Control: no-store` across every `/api/*` and `/lazytuihub.*` endpoint. For native browser `<img>` and `<audio>` HTTP Range requests that cannot attach `Authorization` headers, `AccessHosting` also accepts short-lived DataProtection-signed `?ticket=` tokens issued via `IMediaTicketService` ([MediaTicketService](../../src/LazyTuiHub/Access/MediaTicketService.cs)): tickets are restricted to `GET`/`HEAD`, pinned to one exact request path and one canonical read-only URI, and re-validated against live database grants on every request (`AccountAuthority.AuthenticateMediaTicket`), ensuring revoking a user's grant invalidates outstanding tickets immediately. Unauthenticated access is allowed solely for `POST /api/v1/sessions:authenticateUser` (plus gRPC path), `GET`/`HEAD /api/v1/workspace:inspectWorkspaceStatus`, and public static/SPA assets (`WebRouteGuard.IsPublicStaticOrSpaPath`).
- **UI & host permission integration**: Host bootstrap (`GET /api/v1/workspace:bootstrap`) returns session identity and URI grants. `/settings/account` manages user creation, device ownership assignment, and outgoing account/device URI grants via `ControlService` (`InspectAccess`, `AddAccessUser`, `AssignDeviceOwner`, `ConfigureAccessGrant`) backed by `AccountAuthority` under the exact same `core/system/users`, `core/system/devices`, `core/accounts/<account>/grants`, and `core/devices/<device>/grants` checks. `DeclaredPage.RequiredReadResource` filters navigation visibility, and `PluginRegistration.FilesystemBrowsePermissions` authorizes `/api/v1/filesystem:browse` alongside system operations write access; UI hiding never substitutes for server authorization. Reconnect inspects session without replaying unknown writes.

### Hierarchical URI ACL and plugin data isolation

- **URI scheme**: `lazytuihub://<plugin>/accounts/<account>/<collection>/<id>` scopes plugin data under the plugin ID bound at load time; sharing management uses `core/accounts/<account>/grants` and `core/devices/<device>/grants`, and device job submission uses `core/devices/<device>/jobs`. Grants cover complete canonical URI segments with independent `read` and `write` flags (enabling write-only job endpoints; denied writes reveal existence only if read is permitted).
- **Ownership & enforcement**: Personal account owners get read/write on their own data by default; other principals (including system admins accessing another user's data) require explicit grants. Plugins enforce account ID and URI visibility across single-item queries, listings, FTS5 searches, pagination cursors, and uniqueness keys ([RssStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Rss/Backend/RssStore.cs) · [ArticleStore](../../plugins/LazyTuiHub.Plugin.TuiHub.Articles/Backend/ArticleStore.cs)). Cross-plugin handoffs (RSS -> Articles) carry the verified principal and grant scope.
- **Current multi-node scope**: The coordinator checks URI grants at planning and dispatch over configured peer credentials; workers enforce the coordinator's account scope and local operation declarations ([AccessTests](../../tests/LazyTuiHub.Tests/AccessTests.cs)). Account mode runs RSS on explicit refresh until schedules persist verified actors.

## Key design trade-offs

- **Direct first-party sessions before OAuth/Kerberos**: Direct HTTPS password sign-in works immediately from headless CLI and Web UI without browser callbacks or a Kerberos KDC. Where OAuth is added later (e.g., external IdPs or RFC 8628 headless consent), OpenIddict can serve standard endpoints backed by the same account service.
- **Separated lifetimes & zero-trust payloads**: User sessions, device credentials, and user delegations have separate storage and lifetimes; task payloads never carry user session tokens.
- **Worker allow-caching with global revocation sequence (target design)**: Primary maintains an instance ID and monotonically incremented `revocation_sequence` bumped atomically on any narrowing change (session revoke, device disable, grant removal). Workers cache allow decisions keyed by credential, account, service, URI/scope, and mode, rejecting stale sequences and clearing cache on reconnect or instance change (bounded by decision TTL; unreachable primary with no valid entry fails closed).
- **Administrator-approved device enrollment & certificate-bound delegation (target design)**: Workers generate an ECDSA P-256 key locally and submit a PKCS#10 CSR; primary returns a pickup secret and pairing code for admin approval (via `.NET CertificateRequest` + mTLS client certs, idempotent pickup). User delegations bind a separate user token to the device cert via RFC 8705 `cnf.x5t#S256`, intersecting user permissions and delegation scope so revoking delegation preserves device-only work while deactivating the device invalidates delegated tokens.

## Open and target scope

An isolated OpenIddict 7.9.0 dual-listener probe verified PKCE auth code, revocation, admin CSR approval, idempotent pickup, mTLS, and certificate-bound tokens (with programmatic consent; headless callback-free PKI validation requires dedicated verification). Remaining target scope and acceptance criteria:
- Credential custody/backup locations for client sessions, device keys, and primary signing keys.
- Administrator-approved CSR enrollment, mTLS worker listener, certificate rotation, and RFC 8705 user delegation (including device-only vs delegated audit trails).
- Worker allow-cache + heartbeat revocation sequence propagation, reconnect cache rebuild, and zero per-page primary auth round trips within a valid scope.
- User/permission groups and scheduled tasks carrying a verified acting principal.
- Full verification that two accounts in one SQLite DB isolate URLs, idempotency keys, search, pagination, and device job grants cleanly.
