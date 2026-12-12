# SubscribeCalendarRequest

**Type:** `object`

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

**Example:**

```json
{
  "subscriptionUri": "",
  "displayName": "",
  "color": "",
  "timeZone": "",
  "calendarId": "",
  "requestId": ""
}
```
