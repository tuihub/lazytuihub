# DisconnectCalDavConnectionResponse

**Type:** `object`

Response for DisconnectCalDavConnection.

- **`deletedCalendarCount`**: `integer`, format: `int32`

  Number of calendars deleted when `delete_calendars` is true.
- **`preservedCalendarCount`**: `integer`, format: `int32`

  Number of calendars preserved as disconnected read-only snapshots when `delete_calendars` is false.

**Example:**

```json
{
  "deletedCalendarCount": 1,
  "preservedCalendarCount": 1
}
```
