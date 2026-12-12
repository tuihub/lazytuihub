# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars:subscribeCalendar

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars:subscribeCalendar`
- **Operation ID:** `CalendarService_SubscribeCalendar`
- **Tags:** CalendarService

Subscribes to a remote RFC 5545 `.ics` or `webcal://` calendar feed.
`webcal://` and `webcals://` URIs are normalized to `https://`.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SubscribeCalendarRequest](../models/SubscribeCalendarRequest.md)

Request for SubscribeCalendar.

- **`subscriptionUri` (required)**: `string`

  Required. Remote `.ics`, `http://`, `https://`, `webcal://`, or `webcals://` URI.
- **`calendarId`**: `string`

  Optional. Lowercase hyphenated UUID for the subscription calendar.
- **`color`**: `string`

  Optional. Display accent color (for example `#0f766e`).
- **`displayName`**: `string`

  Optional. User title override. When omitted, the upstream `X-WR-CALNAME` or host is shown.
- **`requestId`**: `string`

  Optional. UUID version 4 deduplicating retries of this subscription request.
- **`timeZone`**: `string`

  Optional. Default IANA time zone identifier.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SubscribeCalendarResponse](../models/SubscribeCalendarResponse.md)

Response for SubscribeCalendar.

- **`calendar`**: [Calendar](../models/Calendar.md)

  The created subscription calendar.
