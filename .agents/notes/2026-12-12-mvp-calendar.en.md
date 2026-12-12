---
status: proposed
category: architecture
---
# MVP calendar, CalDAV, and cross-plugin chronicle

English | [中文](2026-12-12-mvp-calendar.zh.md)

## Effective contract and boundaries

The Calendar plugin (`lazytuihub.plugin.tuihub.calendar`, [LazyTuiHub.Plugin.TuiHub.Calendar](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/)) provides an account-scoped personal calendar, remote `.ics` / CalDAV synchronization engine, and open cross-plugin achievement and activity chronicle backed by SQLite ([storage and DAO](2026-11-17-mvp-storage-dao.en.md) · [account identity](2026-11-19-mvp-account-identity.en.md)).

### RFC 5545 foundation and semantic extensions

- **Standard event core**: Every stored event models an RFC 5545 `VEVENT` (`UID`, `RECURRENCE-ID`, `SUMMARY`, `DESCRIPTION`, `LOCATION`, `URL`, `STATUS`, `CATEGORIES`, `PRIORITY`, `RRULE`, and `EXDATE`), parsed and serialized through `Ical.Net` (8 MiB payload cap). Floating all-day spans store civil `google.type.Date` bounds (`start_date` inclusive, `end_date` exclusive) and resolve against the caller's `viewer_time_zone` at query time; timed events store UTC instants plus an IANA time zone for recurrence expansion. Occurrence expansion caps at 5,000 instances per query and signals `truncated = true` when reached.
- **Orthogonal semantics and importance**: Each event carries a `semantic_kind` (`SCHEDULE`, `RECORD`, or `MILESTONE`) and an `importance` tier bidirectionally aligned with RFC 5545 `PRIORITY` (`LANDMARK` = `1`, `HIGH` = `2`–`4` canonical `3`, `NORMAL` = `5`–`6` canonical `5`, `LOW` = `7`–`9` canonical `7`, unspecified = `0`), plus optional `badge`, `target_reference` (`data_type`, `key`, `route_uri`), and flat string `attributes`.
- **Lossless `.ics` round-tripping**: Standard calendars consume exported `.ics` documents directly via `PRIORITY` and `VEVENT` fields, while LazyTuiHub preserves extended fields through `X-LAZYTUIHUB-KIND`, `X-LAZYTUIHUB-IMPORTANCE`, `X-LAZYTUIHUB-BADGE`, `X-LAZYTUIHUB-PLUGIN`, `X-LAZYTUIHUB-TARGET-{TYPE,KEY,ROUTE}`, and `X-LAZYTUIHUB-ATTR-*` properties.

### Subscriptions, CalDAV two-way sync, and security boundaries

| Source kind | Write model | Synchronization & retention contract |
| --- | --- | --- |
| `LOCAL` | User-editable | Direct CRUD plus local `.ics` import (`replace_existing` optional) and `.ics` export. |
| `SUBSCRIPTION` | Read-only events; editable display overrides | Normalizes `webcal://` and `webcals://` to `https://`. Refreshes on demand and via the periodic `calendar.sync-subscriptions` workflow pipeline (`builtin.http-fetch` -> `calendar.apply-subscription`); fetch or parse failures retain previously synced events and persist `last_sync_error`. |
| `CALDAV` | Two-way when remote privileges allow (`write`/`write-content`/`all`), else read-only | RFC 6764 / RFC 4791 discovery (`/.well-known/caldav` -> `current-user-principal` -> `calendar-home-set` or direct collection), incremental `getctag` fast-path + `calendar-query` ETag diff + batched `calendar-multiget` (50 per batch), and optimistic `PUT`/`DELETE` concurrency (`If-None-Match: *` on create, `If-Match` on update/delete -> HTTP `412` mapped to `CALDAV_CONFLICT`). |
| `PLUGIN` | Read-only to users; owned by producing plugin | Populated through the 3-channel cross-plugin ledger; users may customize title override, color, and visibility without losing overrides across upstream syncs. |

- **CalDAV hardening**: Account credentials (`CAL_DAV_AUTH_MODE_BASIC` or `CAL_DAV_AUTH_MODE_BEARER`) are encrypted at rest via `IDataProtectionProvider` scoped to `("LazyTuiHub.Calendar.CalDav", account, connectionId)` and never returned over APIs. Multi-status XML parsing enforces `DtdProcessing.Prohibit`, `XmlResolver = null`, and bounded reads. Redirect handling is manual (at most 5 hops), rejects non-HTTP schemes, and strips `Authorization` if an `https://` connection redirects to `http://`. Disconnecting immediately wipes stored credentials and preserves synced calendars locally as read-only snapshots unless `delete_calendars = true`.

### Cross-plugin ledger and lossless enablement

Other plugins can contribute records and milestones without tight host coupling through three equivalent channels:

1. **In-process C# DI (`ICalendarLedger`)**: Strongly typed `EnsurePluginCalendar`, `UpsertPluginEvents`, and `DeletePluginEvents` contracts.
2. **Workflow nodes**: `calendar.upsert-events` and `calendar.delete-events` registered for composable pipelines.
3. **HTTP / Proto AIP API**: `POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginCalendars:syncPluginCalendar` and `POST .../v1/pluginEvents:remove`.

All three channels share idempotent `(ical_uid, recurrence_id)` upsert semantics, preserve user title/color/visibility overrides across syncs, and emit `{ pluginId: "lazytuihub.plugin.tuihub.calendar", type: "calendar.changed" }` SSE invalidations. Disabling Calendar on cold start leaves all other plugins unaffected and retains SQLite tables losslessly until re-enabled.

### Proto AIP API, Web UI, and CLI parity

Calendar exposes a 24-RPC Proto + Google AIP `CalendarService` mounted under `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/*` ([calendar.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar.proto) · [calendar_service.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Calendar/Api/Protos/lazytuihub/calendar/v1/calendar_service.proto) · [API transport and routing](2026-12-12-api-transport-and-routing.en.md)), covering access checks, calendar CRUD (`DELETE` with `?force=true`), subscriptions, refresh, `.ics` import/export, event CRUD, occurrence expansion (`QueryOccurrences`), chronicle aggregation (`SummarizeChronicle`), cross-plugin ledger endpoints, and CalDAV account management.

The embedded Web UI (`plugins/LazyTuiHub.Plugin.TuiHub.Calendar/web`, [MVP Web frontend](2026-12-11-mvp-web-frontend.en.md)) delivers:
- **Unified 4-view workspace**: Day (sticky all-day/milestone band, daily footprint strip, 24-hour overlap-packed timeline, live current-time line), Week (7-day synchronized timeline), Month (6x7 grid prioritizing multi-day/all-day bars and higher-importance milestones before `+N more`), and Year (12-month activity & importance heatmap + Annual Achievement & Footprint Chronicle grouped by month with summary stats, `attributes` chips, and `target_reference.route_uri` links).
- **Filtering, sidebar & inspector**: Semantic (`All` / `Schedules` / `Records & Milestones`) and Importance (`Any` / `Normal+` / `High+` / `Landmark`) filters, interactive mini-month picker, grouped layers (`My Calendars`, `CalDAV`, `Subscriptions`, `Plugin Footprints`), right Inspector with provenance and read-only source cues, bilingual `en-US`/`zh-CN` UI and error localization, SSE cache invalidation, and foreground shortcuts (`T`, `D`/`W`/`M`/`Y`, `ArrowLeft`/`ArrowRight`, `N`).
- **Spectrum 2 dialogs**: Event Editor (auto-creating a default local calendar when none exists), Calendar create/edit, `.ics` Subscription (with retryable initial fetch), CalDAV Connect/Disconnect, and `.ics` Import.

## Key design trade-offs

- **RFC 5545 superset over separate chronicle storage**: Storing schedules, activity records, and milestones in one RFC 5545-compatible table with orthogonal `semantic_kind` and `importance` metadata lets standard `.ics` and CalDAV tools interoperate cleanly while powering unified timelines and annual chronicles.
- **Preservation-first sync and disconnect**: Failed remote refreshes and CalDAV disconnects never discard previously synchronized user history unless explicitly requested.
- **CLI parity**: Core calendar, event, occurrence, `.ics`, and CalDAV operations are registered via `[Capability]` under `--command calendar`:

```sh
mise run run -- --command calendar --action calendars
mise run run -- --command calendar --action create --display-name "Personal" --time-zone "Asia/Shanghai"
mise run run -- --command calendar --action create-event --calendar calendars/CAL_ID --summary "Release" --start-iso 2026-12-12 --all-day true --semantic-kind MILESTONE --importance LANDMARK
mise run run -- --command calendar --action connect-caldav --server-uri https://caldav.example.com --username alice --secret
```

## Open and target scope

Automated coverage spans RFC 5545 parsing/expansion/round-trip tests, CalDAV protocol & security tests, cross-plugin 3-channel ledger tests, CLI capability tests, and embedded Web hosting tests ([Calendar tests](../../tests/LazyTuiHub.Tests/Calendar/)). Live browser verification follows [MVP Web frontend](2026-12-11-mvp-web-frontend.en.md). Out of scope for MVP: CalDAV `VTODO`/`VJOURNAL` tasks, attendee `iTIP` email scheduling invitations, and drag-to-resize timeline editing.
