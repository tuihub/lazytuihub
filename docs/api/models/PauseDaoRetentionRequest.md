# PauseDaoRetentionRequest

**Type:** `object`

Request for PauseDaoRetention.

- **`collection` (required)**: `string`

  Required. Logical KV collection name within the owner scope.
- **`owner` (required)**: `string`

  Required. Plugin identifier owning the registered retention target.

**Example:**

```json
{
  "owner": "",
  "collection": ""
}
```
