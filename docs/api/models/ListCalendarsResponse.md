# ListCalendarsResponse

**Type:** `object`

Response for ListCalendars.

- **`calendars`**: array of [Calendar](../models/Calendar.md)

  The calendars visible to the caller in this page.
- **`nextPageToken`**: `string`

  Continuation token for the next page, or empty when complete.

**Example:**

```json
{
  "calendars": [
    {}
  ],
  "nextPageToken": ""
}
```
