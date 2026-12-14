# ConnectAudioAccountResponse

**Type:** `object`

Response for ConnectAudioAccount.

- **`connection`**: [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Connected audio account summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio works synchronized during connect.

**Example:**

```json
{
  "connection": {},
  "syncedCount": 1
}
```
