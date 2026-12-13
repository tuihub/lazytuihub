# RetentionTargetView

**Type:** `object`

Combined persisted state and live status of a registered retention target.

- **`reason`**: `string`, readOnly

  Output only. Diagnostic explanation when cleanup failed, if any.
- **`saved`**: [RetentionRecordInfo](../models/RetentionRecordInfo.md), readOnly

  Output only. Persisted retention target record.
- **`state`**: `string`, readOnly

  Output only. Live retention state such as `ready`, `paused`, or `failed`.

**Example:**

```json
{
  "saved": {},
  "state": "",
  "reason": ""
}
```
