# RetentionTargetView

**Type:** `object`

Combined persisted state and live status of a delegated retention target.

- **`reason`**: `string`, readOnly

  Output only. Diagnostic explanation when cleanup cannot run, if any.
- **`saved`**: [RetentionRecordInfo](../models/RetentionRecordInfo.md), readOnly

  Output only. Persisted retention target record.
- **`state`**: `string`, readOnly

  Output only. Live retention state such as `active`, `paused`, or `missing`.

**Example:**

```json
{
  "saved": {},
  "state": "",
  "reason": ""
}
```
