---
status: proposed
category: architecture
---
# MVP 日历、CalDAV 与跨插件日历账本

[English](2026-12-12-mvp-calendar.en.md) | 中文

## 有效契约与边界

Calendar 插件（`lazytuihub.plugin.tuihub.calendar`，[LazyTuiHub.Plugin.TuiHub.Calendar](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/)）基于 SQLite 提供账户隔离的个人日历、远程 `.ics`／CalDAV 同步引擎以及开放的跨插件日历账本（[存储与 DAO](2026-11-17-mvp-storage-dao.zh.md) · [账户身份](2026-11-19-mvp-account-identity.zh.md)）。

### 纯标准 RFC 5545 基础模型

- **通用标准事件核心**：事件以通用的 RFC 5545 `VEVENT` 建模（`UID`、`RECURRENCE-ID`、`SUMMARY`、`DESCRIPTION`、`LOCATION`、`URL`、`STATUS`、`CATEGORIES`、`PRIORITY`、`RRULE`、`EXDATE`），不引入任何预设语义分类、重要度分级、编年史模型或私有 `X-LAZYTUIHUB-*` 扩展，经 `Ical.Net` 解析与序列化（载荷上限 8 MiB）。浮动全天事件以民用日期 `google.type.Date` 存储（`start_date` 含头、`end_date` 不含尾）并在查询时按调用方 `viewer_time_zone` 解析；定时事件存储 UTC 时刻与 IANA 时区用于重复展开。单次展开上限 5,000 条实例，触发时返回 `truncated = true`。
- **标准 `.ics` 往返**：导出的 `.ics` 文档仅包含标准 RFC 5545 `VCALENDAR`/`VEVENT` 属性，可直接与任意通用日历或 CalDAV 客户端无障碍互通；`PRIORITY` 严格校验于 `0..9`（`0` 未定义、`1` 最高至 `9` 最低），`STATUS` 对应 `CONFIRMED`、`TENTATIVE` 与 `CANCELLED`。

### 订阅、CalDAV 双向同步与安全边界

| 来源类型 | 写入模型 | 同步与保留契约 |
| --- | --- | --- |
| `LOCAL` | 用户可编辑 | 支持直接增删改、本地 `.ics` 导入（可选 `replace_existing`）及 `.ics` 导出。 |
| `SUBSCRIPTION` | 事件只读；显示覆盖可编辑 | 自动将 `webcal://` 与 `webcals://` 规范化为 `https://`。支持按需刷新与周期性 `calendar.sync-subscriptions` 工作流（`builtin.http-fetch` -> `calendar.apply-subscription`）；抓取或解析失败时保留先前快照并记录 `last_sync_error`。 |
| `CALDAV` | 远端具备写权限（`write`/`write-content`/`all`）时双向同步，否则只读 | 支持 RFC 6764 / RFC 4791 发现（`/.well-known/caldav` -> `current-user-principal` -> `calendar-home-set` 或直连日历集合）、`getctag` 快速跳过 + `calendar-query` ETag 差异比对 + 分批 `calendar-multiget`（每批 50 条），以及乐观并发 `PUT`/`DELETE`（新建 `If-None-Match: *`，更新／删除 `If-Match`，HTTP `412` 映射为 `CALDAV_CONFLICT`）。 |
| `PLUGIN` | 用户只读；归属产出插件 | 经三通道跨插件账本写入（`owner_plugin_id` 与 `external_calendar_key` 保留在 `Calendar` 容器上）；用户可自定义标题覆盖、主题色与可见性，且在上游再次同步时保持不丢失。 |

- **CalDAV 安全加固**：账户凭据（`CAL_DAV_AUTH_MODE_BASIC` 或 `CAL_DAV_AUTH_MODE_BEARER`）经绑定至 `("LazyTuiHub.Calendar.CalDav", account, connectionId)` 的 `IDataProtectionProvider` 加密持久化，且绝不在 API 中回传。Multi-status XML 解析强制 `DtdProcessing.Prohibit`、`XmlResolver = null` 与有界读取。重定向手动处理（最多 5 跳），拒绝非 HTTP 协议，且在 `https://` 降级重定向至 `http://` 时自动剥离 `Authorization` 头。断开连接立即擦除凭据，默认保留本地已同步日历为只读快照，除非显式传入 `delete_calendars = true`。

### 跨插件账本与无损启停

其他插件可通过三种等价通道向日历写入标准 RFC 5545 事件，且无需与宿主紧耦合：

1. **进程内 C# DI（`ICalendarLedger`）**：强类型 `EnsurePluginCalendar`、`UpsertPluginEvents` 与 `DeletePluginEvents` 契约。
2. **工作流节点**：注册 `calendar.upsert-events` 与 `calendar.delete-events` 供可组合管道调用。
3. **HTTP / Proto AIP API**：`POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginCalendars:syncPluginCalendar` 与 `POST .../v1/pluginEvents:remove`。

三条通道共享基于 `(ical_uid, recurrence_id)` 的幂等 upsert 语义，在上游同步时保留用户标题／颜色／可见性覆盖，并广播 `{ pluginId: "lazytuihub.plugin.tuihub.calendar", type: "calendar.changed" }` SSE 失效事件。冷启动停用 Calendar 不影响其他插件，且 SQLite 数据无损保留至重新启用。

### Proto AIP API、Web UI 与 CLI 对等能力

Calendar 在 `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/*` 暴露包含 23 个 RPC 的 Proto + Google AIP `CalendarService`（[calendar.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar.proto) · [calendar_service.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar_service.proto) · [API 传输与路由](2026-12-12-api-transport-and-routing.zh.md)），覆盖权限检查、日历 CRUD（`DELETE` 支持 `?force=true`）、订阅、刷新、`.ics` 导入导出、事件 CRUD、实例展开（`QueryOccurrences`）、跨插件账本及 CalDAV 连接管理。

[日历 Web 界面](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/web/)将本地、CalDAV、订阅与插件日历统一呈现在同一工作区中，按来源决定编辑权限，且四种视图共享日期选择、实例数据与详情栏（[MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)）：

- **定位与空间过渡**：点选跨日或重复事件实例后，导航锚定在被点击的具体日期。日视图与周视图共享同一时间轴，通过列宽展开与收起保持滚动位置；年视图与月视图共享同一月历网格。Web Animations API FLIP 过渡在视图切换前后匹配共享月份、日期数字与日程条目（同时平滑淡入外围网格），支持随时打断，并在开启 `reducedMotion` 或 `prefers-reduced-motion` 时直接跳过动画。支持工具栏按钮、方向键、触控横滑翻页及快捷键（`T`、`D`、`W`、`M`、`Y`、`N`）。
- **年度窗口缓存与响应式布局**：各视图在同一年度和搜索条件下共享单次实例查询（覆盖年初前 7 天至年末后 14 天），跨年切换通过 `keepPreviousData` 消除闪烁，并由 SSE 通知驱动刷新。中间主日历舞台紧贴单一共享 `1 px` 分割线铺展，避免多余外框嵌套。容器 `>= 1040 px` 时常驻左右侧栏槽位，展开／折叠以定宽内层配合外层轨道平滑推拉且无文字重排（遵循 `reducedMotion` 与 `prefers-reduced-motion`），并在交界处提供隐藏式拖拽／键盘调宽分割线（双击恢复默认），在 `context.storage` 中记忆期望像素宽度，窗口缩窄时按比例临时让位以始终保障主画布不少于 `520 px` 并在拉宽时无损回弹；`680–1039 px` 切换为带对称进退场动画的覆盖抽屉；`< 680 px` 在月历点阵下方内联展示当日日程，并以带进退场动画的底部抽屉承载事件详情。年视图按容器宽度自适应 2–4 列。
- **事件编辑、确认流转与时间选择体验**：Spectrum 2 弹窗以标题、所属日历和采用 CSS `subgrid` 对齐轨道的排程卡片为核心，自动以复合格式展示可读时长。起止日期（`DateFieldPicker`）与 24 小时起止时间（`TimeSlotPicker`）均支持键盘分段输入，并直接通过点击输入框触发弹出层：日期打开单月 `Calendar` 弹出层，时间打开按内容自适应宽度的 15 分钟刻度列表（`min-width: var(--trigger-width)`、`width: max-content`、`placement="bottom end"`、`scrollbar-gutter: stable`），打开即自动居中至当前时刻，并在结束时间提供快捷时长标签与相对时长提示。调整开始时间时按原时长同步平移结束时间；全天事件展示含尾日期并按 RFC 5545 不含尾边界持久化。基于操作频率与风险分层，可写的 `TENTATIVE` 事件提供低摩擦的「待定 -> 已确认」快捷路径——详情栏底栏左侧常驻强调主按钮 **确认日程**（发送 `PATCH ?updateMask=confirmation`，与右侧编辑／删除物理隔离），编辑弹窗顶部提供内联 **转为已确认** 按钮——而低频的完整三态 `状态` 切换则与链接、分类和优先级一同收在按需展开的「更多选项」中；无可写日历时首次保存自动创建默认本地日历。界面提供 `en-US` 与 `zh-CN` 双语，并覆盖日历、订阅、CalDAV 与 `.ics` 导入导出管理。

## 关键设计取舍

- **确认状态与大致时间视觉语义**：确认状态与时间精度采用互不干扰的正交视觉通道，彻底摒弃外围虚线框与拟物明暗渐变。`CONFIRMED` 事件以无框纯平底色与饱和左脊表达；`TENTATIVE` 事件在时间轴卡片、月视图横条／条目及当日日程中统一采用 45° 斜向细条纹底色（辅以空心圆点与状态标签）；`CANCELLED` 事件退行为浅灰幽灵底色、低饱和左脊与标题删除线。用户和插件可独立为定时事件标记「大致时间」（`approximate`，全天事件自动忽略），在工作区本地保留而不改变 RFC 5545 `STATUS`、实际起止时刻、范围查询或重复展开。沿时间轴方向（日／周时间轴 Y 轴与月视图跨日横条 X 轴），大致时间卡片仅对底层背景的真实起止端施加窄幅纯 Alpha `mask-image` 边界渐隐——前景文字保持完全锐利、跨日午夜切分保持平直——而月视图单日条目、当日日程与详情栏等非时间轴列表保持纯平面，通过柔和光环圆点、`~` 时间前缀与状态标签传达而不污染事件标题。标准 `.ics` 与 CalDAV 仅传输记录时刻，同一条定时事件再次同步或重导时保留工作区的 `approximate` 标记。
- **保留优先的同步与断开策略**：远端刷新失败与 CalDAV 断开连接默认绝不清空历史事件，除非用户显式确认删除。
- **CLI 对等能力**：核心日历、事件、实例展开、`.ics` 与 CalDAV 操作通过 `[Capability]` 注册至 `--command calendar`：

```sh
mise run run -- --command calendar --action calendars
mise run run -- --command calendar --action create --display-name "Personal" --time-zone "Asia/Shanghai"
mise run run -- --command calendar --action create-event --calendar calendars/CAL_ID --summary "Release" --start-iso 2026-12-12 --all-day true --priority 1
mise run run -- --command calendar --action connect-caldav --server-uri https://caldav.example.com --username alice --secret
```

## 开放范围与验证基线

自动化测试覆盖 RFC 5545 解析／展开／往返、CalDAV 协议与安全边界、跨插件三通道账本、CLI 能力以及内嵌 Web 托管（[Calendar 测试](../../tests/LazyTuiHub.Tests/Calendar/)）。真实浏览器验收遵循 [MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)。MVP 范围暂不含 CalDAV `VTODO`/`VJOURNAL` 待办、邮件 `iTIP` 邀请流转以及时间轴拖拽改时。
