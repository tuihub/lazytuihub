# RefreshCalendarResponse

**Type:** `object`

Response for RefreshCalendar.

- **`calendar`**: [Calendar](../models/Calendar.md)

  Updated calendar state after the refresh attempt.
- **`removedEventCount`**: `integer`, format: `int32`

  Number of stale upstream events pruned during snapshot reconciliation.
- **`upsertedEventCount`**: `integer`, format: `int32`

  Number of events inserted or updated from the fetched `.ics` snapshot.

**Example:**

```json
{
  "calendar": {},
  "upsertedEventCount": 1,
  "removedEventCount": 1
}
```
