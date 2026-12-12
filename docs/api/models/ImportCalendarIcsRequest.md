# ImportCalendarIcsRequest

**Type:** `object`

Request for ImportCalendarIcs.

- **`icsContent` (required)**: `string`

  Required. UTF-8 RFC 5545 `.ics` payload up to 8 MiB.
- **`name` (required)**: `string`

  Required. The target local calendar name, `calendars/{calendar}`.
- **`replaceExisting`**: `boolean`

  Optional. When true, removes existing events in this local calendar absent from the payload.

**Example:**

```json
{
  "name": "",
  "icsContent": "",
  "replaceExisting": true
}
```
