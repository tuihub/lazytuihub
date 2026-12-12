# DaoCapabilityInfo

**Type:** `object`

A DAO capability published by a storage provider plugin.

- **`backend`**: `string`, readOnly

  Output only. Storage backend identifier such as `sqlite`.
- **`contract`**: `string`, readOnly

  Output only. Logical DAO contract name.
- **`instance`**: `string`, readOnly

  Output only. Storage instance name such as `workspace`.
- **`mode`**: `string`, readOnly

  Output only. Access mode such as `Portable`, `BackendSpecific`, or `Native`.

**Example:**

```json
{
  "mode": "",
  "contract": "",
  "instance": "",
  "backend": ""
}
```
