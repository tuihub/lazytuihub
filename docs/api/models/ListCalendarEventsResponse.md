# ListCalendarEventsResponse

**Type:** `object`

Response for ListCalendarEvents.

- **`calendarEvents`**: array of [CalendarEvent](../models/CalendarEvent.md)

  Stored event definitions belonging to the requested calendar.
- **`nextPageToken`**: `string`

  Continuation token for the next page, or empty when complete.

**Example:**

```json
{
  "calendarEvents": [
    {}
  ],
  "nextPageToken": ""
}
```
