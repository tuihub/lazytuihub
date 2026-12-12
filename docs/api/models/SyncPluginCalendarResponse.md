# SyncPluginCalendarResponse

**Type:** `object`

Response for SyncPluginCalendar.

- **`calendar`**: [Calendar](../models/Calendar.md)

  The ensured or updated plugin calendar.
- **`removedEventCount`**: `integer`, format: `int32`

  Number of events pruned when `prune_missing_events` is true.
- **`upsertedEventCount`**: `integer`, format: `int32`

  Number of events inserted or updated.

**Example:**

```json
{
  "calendar": {},
  "upsertedEventCount": 1,
  "removedEventCount": 1
}
```
