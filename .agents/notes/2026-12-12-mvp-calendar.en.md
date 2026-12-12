---
status: proposed
category: architecture
---
# MVP calendar, CalDAV, and cross-plugin ledger

English | [中文](2026-12-12-mvp-calendar.zh.md)

## Effective contract and boundaries

The Calendar plugin (`lazytuihub.plugin.tuihub.calendar`, [LazyTuiHub.Plugin.TuiHub.Calendar](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/)) provides an account-scoped personal calendar, remote `.ics` / CalDAV synchronization engine, and open cross-plugin calendar ledger backed by SQLite ([storage and DAO](2026-11-17-mvp-storage-dao.en.md) · [account identity](2026-11-19-mvp-account-identity.en.md)).

### Pure RFC 5545 foundation

- **Standard event core**: Each event uses a neutral RFC 5545 `VEVENT` (`UID`, `RECURRENCE-ID`, `SUMMARY`, `DESCRIPTION`, `LOCATION`, `URL`, `STATUS`, `CATEGORIES`, `PRIORITY`, `RRULE`, and `EXDATE`) with zero opinionated semantic kinds, importance tiers, chronicle models, or custom `X-LAZYTUIHUB-*` extensions. Events are parsed and serialized through `Ical.Net` (8 MiB payload cap). Floating all-day spans store civil `google.type.Date` bounds (`start_date` inclusive, `end_date` exclusive) and resolve against the caller's `viewer_time_zone` at query time; timed events store UTC instants plus an IANA time zone for recurrence expansion. Occurrence expansion caps at 5,000 instances per query and signals `truncated = true` when reached.
- **Standard `.ics` round-tripping**: Exported `.ics` documents emit clean RFC 5545 `VCALENDAR`/`VEVENT` properties directly interoperable with any standard iCalendar or CalDAV client, with `PRIORITY` validated in `0..9` (`0` undefined, `1` highest through `9` lowest) and `STATUS` mapped across `CONFIRMED`, `TENTATIVE`, and `CANCELLED`.

### Subscriptions, CalDAV two-way sync, and security boundaries

| Source kind | Write model | Synchronization & retention contract |
| --- | --- | --- |
| `LOCAL` | User-editable | Direct CRUD plus local `.ics` import (`replace_existing` optional) and `.ics` export. |
| `SUBSCRIPTION` | Read-only events; editable display overrides | Normalizes `webcal://` and `webcals://` to `https://`. Refreshes on demand and via the periodic `calendar.sync-subscriptions` workflow pipeline (`builtin.http-fetch` -> `calendar.apply-subscription`); fetch or parse failures retain previously synced events and persist `last_sync_error`. |
| `CALDAV` | Two-way when remote privileges allow (`write`/`write-content`/`all`), else read-only | RFC 6764 / RFC 4791 discovery (`/.well-known/caldav` -> `current-user-principal` -> `calendar-home-set` or direct collection), incremental `getctag` fast-path + `calendar-query` ETag diff + batched `calendar-multiget` (50 per batch), and optimistic `PUT`/`DELETE` concurrency (`If-None-Match: *` on create, `If-Match` on update/delete -> HTTP `412` mapped to `CALDAV_CONFLICT`). |
| `PLUGIN` | Read-only to users; owned by producing plugin | Populated through the 3-channel cross-plugin ledger (`owner_plugin_id` and `external_calendar_key` stored on the `Calendar` container); users may customize title override, color, and visibility without losing overrides across upstream syncs. |

- **CalDAV hardening**: Account credentials (`CAL_DAV_AUTH_MODE_BASIC` or `CAL_DAV_AUTH_MODE_BEARER`) are encrypted at rest via `IDataProtectionProvider` scoped to `("LazyTuiHub.Calendar.CalDav", account, connectionId)` and never returned over APIs. Multi-status XML parsing enforces `DtdProcessing.Prohibit`, `XmlResolver = null`, and bounded reads. Redirect handling is manual (at most 5 hops), rejects non-HTTP schemes, and strips `Authorization` if an `https://` connection redirects to `http://`. Disconnecting immediately wipes stored credentials and preserves synced calendars locally as read-only snapshots unless `delete_calendars = true`.

### Cross-plugin ledger and lossless enablement

Other plugins can contribute standard RFC 5545 events without tight host coupling through three equivalent channels:

1. **In-process C# DI (`ICalendarLedger`)**: Strongly typed `EnsurePluginCalendar`, `UpsertPluginEvents`, and `DeletePluginEvents` contracts.
2. **Workflow nodes**: `calendar.upsert-events` and `calendar.delete-events` registered for composable pipelines.
3. **HTTP / Proto AIP API**: `POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginCalendars:syncPluginCalendar` and `POST .../v1/pluginEvents:remove`.

All three channels share idempotent `(ical_uid, recurrence_id)` upsert semantics, preserve user title/color/visibility overrides across syncs, and emit `{ pluginId: "lazytuihub.plugin.tuihub.calendar", type: "calendar.changed" }` SSE invalidations. Disabling Calendar on cold start leaves all other plugins unaffected and retains SQLite tables losslessly until re-enabled.

### Proto AIP API, Web UI, and CLI parity

Calendar exposes a 23-RPC Proto + Google AIP `CalendarService` mounted under `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/*` ([calendar.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar.proto) · [calendar_service.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar_service.proto) · [API transport and routing](2026-12-12-api-transport-and-routing.en.md)), covering access checks, calendar CRUD (`DELETE` with `?force=true`), subscriptions, refresh, `.ics` import/export, event CRUD, occurrence expansion (`QueryOccurrences`), cross-plugin ledger endpoints, and CalDAV account management.

The [calendar Web UI](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/web/) presents local, CalDAV, subscription, and plugin calendars in one unified workspace where each source governs write permissions and all four views share date selection, occurrences, and the Inspector ([MVP Web frontend](2026-12-11-mvp-web-frontend.en.md)):

- **Navigation and spatial motion**: Selecting a recurring or multi-day occurrence anchors navigation to the clicked day. Day and Week expand or collapse columns along one shared timeline while preserving scroll position; Year and Month share a unified month grid. Web Animations API FLIP transitions match shared months, day numbers, and occurrences across layout changes (while fading surrounding chrome smoothly), honor interruptions, and bypass motion when `reducedMotion` or `prefers-reduced-motion` is active. Period stepping supports toolbar controls, arrow keys, and touch swipes alongside keyboard shortcuts (`T`, `D`, `W`, `M`, `Y`, `N`).
- **Year-window caching and responsive layout**: All views share one occurrence query per year and search query (padded 7 days before Jan 1 and 14 days after Dec 31) with `keepPreviousData` across year boundaries and live SSE invalidations. The main calendar stage sits flush against single shared `1 px` dividers without redundant outer frames. Containers `>= 1040 px` display docked sidebar and Inspector slots whose widths animate smoothly without reflowing inner content (honoring `reducedMotion` and `prefers-reduced-motion`) and expose subtle drag/keyboard splitters (double-click to reset) persisting preferred pixel widths in `context.storage` while dynamically yielding proportionally on narrow windows to preserve at least `520 px` for the main stage and rebounding losslessly when widened. Containers `680–1039 px` switch side panels to dismissible drawers with symmetric enter/exit transitions; `< 680 px` pair a mobile Month dot grid with an inline selected-day agenda and open event details in an animated bottom sheet. Year adapts across 2–4 columns via container queries.
- **Event editing, confirmation flow, and time precision**: The Spectrum 2 editor leads with title, calendar selector, and a timeline-connected schedule card using CSS `subgrid` rows and compound human-readable durations. Both dates (`DateFieldPicker`) and 24-hour times (`TimeSlotPicker`) support direct keyboard segment entry and open their popovers directly by clicking the input field: dates open a single-month `Calendar` popover, and times open a content-sized 15-minute slot popover (`min-width: var(--trigger-width)`, `width: max-content`, `placement="bottom end"`, `scrollbar-gutter: stable`) that auto-centers on the current time and offers quick-duration presets and relative duration hints on the end time. Moving the start shifts the end preserving duration; all-day events present inclusive civil end dates while storing exclusive RFC 5545 bounds. Guided by operation frequency and risk, writable `TENTATIVE` events expose a low-friction `TENTATIVE -> CONFIRMED` fast path—a leading accent **Confirm** action in the Inspector footer (sending `PATCH ?updateMask=confirmation`, separated from Edit and Delete) and an inline **Mark confirmed** action in the editor header—while keeping full 3-way `Status` transitions alongside URL, categories, and priority inside expandable `More options`. Saving when no writable calendar exists creates a default local calendar automatically. The UI ships in `en-US` and `zh-CN` with full calendar, subscription, CalDAV, and `.ics` import/export management.

## Key design trade-offs

- **Confirmation status and approximate time visuals**: Confirmation status and time precision use orthogonal visual channels without dashed outer borders or skeuomorphic lightness gradients. `CONFIRMED` events render borderless flat tinted surfaces with a saturated left spine; `TENTATIVE` events render crisp 45° diagonal micro-stripes across timeline cards, month bars/pills, and day-agenda items (paired with hollow dots and status tags); `CANCELLED` events recede to pale ghost surfaces with a muted spine and strikethrough titles. Users and plugins can independently mark timed events as `approximate` (ignored for all-day events), retained locally without altering RFC 5545 `STATUS`, stored intervals, query bounds, or recurrence expansion. Along time axes (Day/Week timeline Y-axis and Month multi-day bar X-axis), approximate cards apply a narrow pure-alpha `mask-image` boundary dissolve solely to their background layer at real start/end instants—keeping foreground text sharp and midnight or day splits crisp—while non-axis items (Month single-day pills, Day Agenda, and Inspector) denote approximate timing with a soft halo dot, `~` time prefix, and badge rather than mutating event titles. Standard `.ics` and CalDAV transfers carry recorded times only, and re-syncing or re-importing a matching timed event preserves the workspace's `approximate` flag.
- **Preservation-first sync and disconnect**: Failed remote refreshes and CalDAV disconnects never discard previously synchronized user history unless explicitly requested.
- **CLI parity**: Core calendar, event, occurrence, `.ics`, and CalDAV operations are registered via `[Capability]` under `--command calendar`:

```sh
mise run run -- --command calendar --action calendars
mise run run -- --command calendar --action create --display-name "Personal" --time-zone "Asia/Shanghai"
mise run run -- --command calendar --action create-event --calendar calendars/CAL_ID --summary "Release" --start-iso 2026-12-12 --all-day true --priority 1
mise run run -- --command calendar --action connect-caldav --server-uri https://caldav.example.com --username alice --secret
```

## Open and target scope

Automated coverage spans RFC 5545 parsing/expansion/round-trip tests, CalDAV protocol & security tests, cross-plugin 3-channel ledger tests, CLI capability tests, and embedded Web hosting tests ([Calendar tests](../../tests/LazyTuiHub.Tests/Calendar/)). Live browser verification follows [MVP Web frontend](2026-12-11-mvp-web-frontend.en.md). Out of scope for MVP: CalDAV `VTODO`/`VJOURNAL` tasks, attendee `iTIP` email scheduling invitations, and drag-to-resize timeline editing.
