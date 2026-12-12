# SyncCalDavConnectionResponse

**Type:** `object`

Response for SyncCalDavConnection.

- **`connection`**: [CalDavConnection](../models/CalDavConnection.md)

  Updated CalDAV connection status after synchronization.
- **`processedEventCount`**: `integer`, format: `int32`

  Number of events inserted, updated, or pruned during this pass.
- **`syncedCalendarCount`**: `integer`, format: `int32`

  Number of calendars synchronized during this pass.

**Example:**

```json
{
  "connection": {},
  "syncedCalendarCount": 1,
  "processedEventCount": 1
}
```
