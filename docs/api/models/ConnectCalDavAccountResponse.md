# ConnectCalDavAccountResponse

**Type:** `object`

Response for ConnectCalDavAccount.

- **`calendars`**: array of [Calendar](../models/Calendar.md)

  Discovered and initially synced CalDAV calendars belonging to this connection.
- **`connection`**: [CalDavConnection](../models/CalDavConnection.md)

  The newly connected CalDAV account record (without credentials).

**Example:**

```json
{
  "connection": {},
  "calendars": [
    {}
  ]
}
```
