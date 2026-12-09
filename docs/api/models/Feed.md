# Feed

**Type:** `object`

A locally persisted RSS or Atom subscription.

- **`uri` (required)**: `string`

  Required. The absolute HTTP or HTTPS feed URI. Subscribing stores this URI
  without fetching it. Each URI can have one subscription in this workspace.
- **`canManage`**: `boolean`, readOnly

  Output only. Whether the caller can update, refresh or unsubscribe from this feed.
- **`displayName`**: `string`

  Optional. A reader-facing label. An omitted or empty value uses the most
  recently fetched feed title, or the URI host until a title is available.
  A nonempty label remains unchanged when refreshing the subscription.
- **`name`**: `string`

  Identifier. The subscription name, in the form `feeds/{feed}`.

**Example:**

```json
{
  "name": "",
  "uri": "",
  "displayName": "",
  "canManage": true
}
```
