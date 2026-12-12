# DaoRequirementInfo

**Type:** `object`

A DAO requirement declared by a plugin.

- **`backend`**: `string`, readOnly

  Output only. Required storage backend identifier, if restricted.
- **`contract`**: `string`, readOnly

  Output only. Required DAO contract name.
- **`instance`**: `string`, readOnly

  Output only. Required storage instance name.
- **`key`**: `string`, readOnly

  Output only. Local requirement key within the plugin.
- **`mode`**: `string`, readOnly

  Output only. Required DAO access mode.

**Example:**

```json
{
  "key": "",
  "mode": "",
  "contract": "",
  "instance": "",
  "backend": ""
}
```
