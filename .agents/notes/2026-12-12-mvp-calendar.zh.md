---
status: proposed
category: architecture
---
# MVP 日历、CalDAV 与跨插件足迹编年史

[English](2026-12-12-mvp-calendar.en.md) | 中文

## 有效契约与边界

Calendar 插件（`lazytuihub.plugin.tuihub.calendar`，[LazyTuiHub.Plugin.TuiHub.Calendar](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/)）基于 SQLite 提供账户隔离的个人日历、远程 `.ics`／CalDAV 同步引擎以及开放的跨插件成就与足迹编年史（[存储与 DAO](2026-11-17-mvp-storage-dao.zh.md) · [账户身份](2026-11-19-mvp-account-identity.zh.md)）。

### RFC 5545 基础模型与语义扩展

- **标准事件核心**：每条事件均以标准 RFC 5545 `VEVENT` 建模（`UID`、`RECURRENCE-ID`、`SUMMARY`、`DESCRIPTION`、`LOCATION`、`URL`、`STATUS`、`CATEGORIES`、`PRIORITY`、`RRULE`、`EXDATE`），经 `Ical.Net` 解析与序列化（载荷上限 8 MiB）。浮动全天事件以民用日期 `google.type.Date` 存储（`start_date` 含头、`end_date` 不含尾）并在查询时按调用方 `viewer_time_zone` 解析；定时事件存储 UTC 时刻与 IANA 时区用于重复展开。单次展开上限 5,000 条实例，触发时返回 `truncated = true`。
- **正交语义与重要度**：事件附带 `semantic_kind`（`SCHEDULE`、`RECORD`、`MILESTONE`）及与 RFC 5545 `PRIORITY` 双向映射的 `importance` 分级（`LANDMARK`=`1`、`HIGH`=`2`–`4` 规范值 `3`、`NORMAL`=`5`–`6` 规范值 `5`、`LOW`=`7`–`9` 规范值 `7`、未设置=`0`），并支持可选 `badge`、`target_reference`（`data_type`、`key`、`route_uri`）及扁平字符串 `attributes`。
- **无损 `.ics` 往返**：通用日历客户端可直接读取导出 `.ics` 中的 `PRIORITY` 与标准 `VEVENT` 字段，同时 LazyTuiHub 通过 `X-LAZYTUIHUB-KIND`、`X-LAZYTUIHUB-IMPORTANCE`、`X-LAZYTUIHUB-BADGE`、`X-LAZYTUIHUB-PLUGIN`、`X-LAZYTUIHUB-TARGET-{TYPE,KEY,ROUTE}` 与 `X-LAZYTUIHUB-ATTR-*` 完整往返保留扩展语义。

### 订阅、CalDAV 双向同步与安全边界

| 来源类型 | 写入模型 | 同步与保留契约 |
| --- | --- | --- |
| `LOCAL` | 用户可编辑 | 支持直接增删改、本地 `.ics` 导入（可选 `replace_existing`）及 `.ics` 导出。 |
| `SUBSCRIPTION` | 事件只读；显示覆盖可编辑 | 自动将 `webcal://` 与 `webcals://` 规范化为 `https://`。支持按需刷新与周期性 `calendar.sync-subscriptions` 工作流（`builtin.http-fetch` -> `calendar.apply-subscription`）；抓取或解析失败时保留先前快照并记录 `last_sync_error`。 |
| `CALDAV` | 远端具备写权限（`write`/`write-content`/`all`）时双向同步，否则只读 | 支持 RFC 6764 / RFC 4791 发现（`/.well-known/caldav` -> `current-user-principal` -> `calendar-home-set` 或直连日历集合）、`getctag` 快速跳过 + `calendar-query` ETag 差异比对 + 分批 `calendar-multiget`（每批 50 条），以及乐观并发 `PUT`/`DELETE`（新建 `If-None-Match: *`，更新／删除 `If-Match`，HTTP `412` 映射为 `CALDAV_CONFLICT`）。 |
| `PLUGIN` | 用户只读；归属产出插件 | 经三通道跨插件账本写入；用户可自定义标题覆盖、主题色与可见性，且在上游再次同步时保持不丢失。 |

- **CalDAV 安全加固**：账户凭据（`CAL_DAV_AUTH_MODE_BASIC` 或 `CAL_DAV_AUTH_MODE_BEARER`）经绑定至 `("LazyTuiHub.Calendar.CalDav", account, connectionId)` 的 `IDataProtectionProvider` 加密持久化，且绝不在 API 中回传。Multi-status XML 解析强制 `DtdProcessing.Prohibit`、`XmlResolver = null` 与有界读取。重定向手动处理（最多 5 跳），拒绝非 HTTP 协议，且在 `https://` 降级重定向至 `http://` 时自动剥离 `Authorization` 头。断开连接立即擦除凭据，默认保留本地已同步日历为只读快照，除非显式传入 `delete_calendars = true`。

### 跨插件账本与无损启停

其他插件可通过三种等价通道向日历写入活动记录与里程碑，且无需与宿主紧耦合：

1. **进程内 C# DI（`ICalendarLedger`）**：强类型 `EnsurePluginCalendar`、`UpsertPluginEvents` 与 `DeletePluginEvents` 契约。
2. **工作流节点**：注册 `calendar.upsert-events` 与 `calendar.delete-events` 供可组合管道调用。
3. **HTTP / Proto AIP API**：`POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginCalendars:syncPluginCalendar` 与 `POST .../v1/pluginEvents:remove`。

三条通道共享基于 `(ical_uid, recurrence_id)` 的幂等 upsert 语义，在上游同步时保留用户标题／颜色／可见性覆盖，并广播 `{ pluginId: "lazytuihub.plugin.tuihub.calendar", type: "calendar.changed" }` SSE 失效事件。冷启动停用 Calendar 不影响其他插件，且 SQLite 数据无损保留至重新启用。

### Proto AIP API、Web UI 与 CLI 对等能力

Calendar 在 `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/*` 暴露包含 24 个 RPC 的 Proto + Google AIP `CalendarService`（[calendar.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar.proto) · [calendar_service.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar_service.proto) · [API 传输与路由](2026-12-12-api-transport-and-routing.zh.md)），覆盖权限检查、日历 CRUD（`DELETE` 支持 `?force=true`）、订阅、刷新、`.ics` 导入导出、事件 CRUD、实例展开（`QueryOccurrences`）、编年史汇总（`SummarizeChronicle`）、跨插件账本及 CalDAV 连接管理。

内嵌 Web UI（`plugins/LazyTuiHub.Plugin.TuiHub.Calendar/web`，[MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)）交付：
- **统一四视图工作区**：日视图（吸顶全天与里程碑栏、当日足迹汇总条、24 小时重叠自动分栏时间轴、当前时间红线）、周视图（7 天同步时间网格）、月视图（6×7 网格优先展示跨日／全天条与高重要度里程碑，超出后折叠为 `+N`）以及年视图（12 月活动与重要度热力图 + 按月分组的年度足迹与成就回顾卡片，呈现统计摘要、`attributes` 标签及 `target_reference.route_uri` 跳转）。
- **筛选、侧边栏与检查器**：语义筛选（全部／日程计划／足迹与里程碑）与重要度筛选（全部／普通及以上／重要及以上／仅里程碑级）、交互式迷你月历、分组图层（我的日历、CalDAV 日历、订阅日历、插件足迹）、含来源归属与只读提示的右侧详情栏、`en-US`/`zh-CN` 双语文案与错误码本地化、SSE 缓存失效及前台快捷键（`T`、`D`/`W`/`M`/`Y`、`ArrowLeft`/`ArrowRight`、`N`）。
- **Spectrum 2 弹窗**：事件编辑器（无本地日历时自动创建默认日历）、日历新建／编辑、`.ics` 订阅（支持首抓失败重试）、CalDAV 连接／断开以及 `.ics` 导入。

## 关键设计取舍

- **以 RFC 5545 超集统一编年史与日程**：将日程、活动记录与里程碑统一存储在兼容 RFC 5545 的事件表中并附加正交 `semantic_kind` 与 `importance`，既保证与通用 `.ics`／CalDAV 客户端互通，又支撑统一时间轴与年度成就回顾。
- **保留优先的同步与断开策略**：远端刷新失败与 CalDAV 断开连接默认绝不清空历史事件，除非用户显式确认删除。
- **CLI 对等能力**：核心日历、事件、实例展开、`.ics` 与 CalDAV 操作通过 `[Capability]` 注册至 `--command calendar`：

```sh
mise run run -- --command calendar --action calendars
mise run run -- --command calendar --action create --display-name "Personal" --time-zone "Asia/Shanghai"
mise run run -- --command calendar --action create-event --calendar calendars/CAL_ID --summary "Release" --start-iso 2026-12-12 --all-day true --semantic-kind MILESTONE --importance LANDMARK
mise run run -- --command calendar --action connect-caldav --server-uri https://caldav.example.com --username alice --secret
```

## 开放范围与验证基线

自动化测试覆盖 RFC 5545 解析／展开／往返、CalDAV 协议与安全边界、跨插件三通道账本、CLI 能力以及内嵌 Web 托管（[Calendar 测试](../../tests/LazyTuiHub.Tests/Calendar/)）。真实浏览器验收遵循 [MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)。MVP 范围暂不含 CalDAV `VTODO`/`VJOURNAL` 待办、邮件 `iTIP` 邀请流转以及时间轴拖拽改时。
