# LibraryScopeCounts

**Type:** `object`

Library game counts partitioned by shelf scope.

- **`allCount`**: `integer`, format: `int32`, readOnly

  Output only. Total number of games in the library.
- **`installedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of games with at least one local installation.
- **`needsMatchCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of games that have no linked catalog provider yet.
- **`onlineCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of games linked to at least one online account.

**Example:**

```json
{
  "allCount": 1,
  "installedCount": 1,
  "onlineCount": 1,
  "needsMatchCount": 1
}
```
