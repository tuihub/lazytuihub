# ListCalDavConnectionsResponse

**Type:** `object`

Response for ListCalDavConnections.

- **`calDavConnections`**: array of [CalDavConnection](../models/CalDavConnection.md)

  Configured CalDAV connections visible to the caller in this page.
- **`nextPageToken`**: `string`

  Continuation token for the next page, or empty when complete.

**Example:**

```json
{
  "calDavConnections": [
    {}
  ],
  "nextPageToken": ""
}
```
