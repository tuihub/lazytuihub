# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}/events

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}/events`
- **Operation ID:** `CalendarService_CreateCalendarEvent`
- **Tags:** CalendarService

Creates an event inside a local calendar. Subscription and plugin calendars
reject direct user creation with FAILED_PRECONDITION (`CALENDAR_READ_ONLY`).

## Effective servers

- `/`

## Path parameters

- **`calendar` (required)**: `string`

  The calendar id.

## Query parameters

- **`calendarEventId`**: `string`

  Optional. Lowercase hyphenated UUID for the event. Generated when omitted.
- **`requestId`**: `string`

  Optional. UUID version 4 deduplicating retries of this creation request.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [CalendarEvent](../models/CalendarEvent.md)

A standard RFC 5545 calendar event (`VEVENT`).

- **`summary` (required)**: `string`

  Required. Short event title corresponding to RFC 5545 `SUMMARY`.
- **`allDay`**: `boolean`

  Optional. Whether this event uses floating all-day `VALUE=DATE` bounds (`start_date` and `end_date`).
- **`approximate`**: `boolean`

  Optional. Whether `start_time` and `end_time` represent approximate rather than exact bounds.
  Ignored when `all_day` is true. Retained locally in the workspace without altering stored
  intervals or RFC 5545 iCalendar / CalDAV payloads.
- **`categories`**: `array of string`

  Optional. Category tags corresponding to RFC 5545 `CATEGORIES`.
- **`confirmation`**: `string`, format: `enum`, possible values: `"EVENT_CONFIRMATION_UNSPECIFIED", "CONFIRMED", "TENTATIVE", "CANCELLED"`

  Optional. RFC 5545 event confirmation (`STATUS`: `CONFIRMED`, `TENTATIVE`, or `CANCELLED`). Defaults to `CONFIRMED`.
- **`createTime`**: `string`, format: `date-time`, readOnly

  Output only. Creation timestamp recorded by the workspace.
- **`description`**: `string`

  Optional. Detailed notes corresponding to RFC 5545 `DESCRIPTION`.
- **`endDate`**: `string`, format: `date`

  Optional. Exclusive floating civil end date when `all_day` is true.
- **`endTime`**: `string`, format: `date-time`

  Optional. Event end instant for timed events (`all_day` is false).
- **`exceptionTimes`**: `array`

  Optional. Excluded recurrence start instants corresponding to RFC 5545 `EXDATE`.

  **Items:**

  `string`, format: `date-time`
- **`icalUid`**: `string`

  Optional. RFC 5545 `UID` identifying this event across imports and syncs.
  Generated automatically when omitted on creation.
- **`location`**: `string`

  Optional. Physical or virtual venue corresponding to RFC 5545 `LOCATION`.
- **`name`**: `string`

  Identifier. The event resource name, `calendars/{calendar}/events/{calendar_event}`.
- **`priority`**: `integer`, format: `int32`

  Optional. RFC 5545 `PRIORITY` (`0` undefined, `1` highest through `9` lowest).
- **`readOnly`**: `boolean`, readOnly

  Output only. Whether direct user modification or deletion of this event is blocked.
- **`recurrenceId`**: `string`

  Optional. RFC 5545 `RECURRENCE-ID` token when this event overrides one instance of a recurring series.
- **`recurrenceRule`**: `string`

  Optional. RFC 5545 `RRULE` expression without a leading `RRULE:` prefix.
- **`startDate`**: `string`, format: `date`

  Optional. Floating civil start date when `all_day` is true.
- **`startTime`**: `string`, format: `date-time`

  Optional. Event start instant for timed events (`all_day` is false).
- **`timeZone`**: `string`

  Optional. IANA time zone identifier associated with `start_time` and recurrence expansion.
- **`updateTime`**: `string`, format: `date-time`, readOnly

  Output only. Last modification timestamp recorded by the workspace.
- **`uri`**: `string`

  Optional. Associated link corresponding to RFC 5545 `URL`.

## Responses

### 200 OK

**Content type:** `application/json`

*Schema `CalendarEvent` is shown above.*
