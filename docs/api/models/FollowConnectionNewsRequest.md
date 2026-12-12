# FollowConnectionNewsRequest

**Type:** `object`

Request for FollowConnectionNews.

- **`connection` (required)**: `string`

  Required. Connection resource path in the form `connections/{connection}`.
- **`refresh`**: `boolean`

  Optional. Whether to immediately refresh subscribed news feeds. Defaults to
  true when omitted.

**Example:**

```json
{
  "connection": "",
  "refresh": true
}
```
