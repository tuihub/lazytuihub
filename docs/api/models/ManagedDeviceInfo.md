# ManagedDeviceInfo

**Type:** `object`

Ownership record linking a cluster device identifier to its owner user.

- **`device`**: `string`, readOnly

  Output only. Cluster device identifier.
- **`ownerAccount`**: `string`, readOnly

  Output only. Personal account identifier of the device owner.
- **`ownerUsername`**: `string`, readOnly

  Output only. Login username of the device owner.

**Example:**

```json
{
  "device": "",
  "ownerUsername": "",
  "ownerAccount": ""
}
```
