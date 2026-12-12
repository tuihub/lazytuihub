# PluginRecordView

**Type:** `object`

Combined saved metadata and runtime activation observation for a plugin.

- **`activation`**: `string`, readOnly

  Output only. Activation status such as `active`, `disabled`, `blocked`,
  `maintenance`, `inactive`, or `failed`.
- **`availability`**: `string`, readOnly

  Output only. Assembly availability status such as `present`, `missing`, or
  `load-failed`.
- **`reason`**: `string`, readOnly

  Output only. Diagnostic message explaining blocked or failed state, if any.
- **`saved`**: [SavedPluginRecord](../models/SavedPluginRecord.md), readOnly

  Output only. Saved plugin record persisted in the workspace catalog.

**Example:**

```json
{
  "saved": {},
  "availability": "",
  "activation": "",
  "reason": ""
}
```
