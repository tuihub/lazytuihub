# AudioScopeCounts

**Type:** `object`

Audio work counts grouped by core mechanism scope.

- **`all`**: `integer`, format: `int32`, readOnly

  Output only. Total audio works visible to the caller.
- **`continueListening`**: `integer`, format: `int32`, readOnly

  Output only. Works with unfinished playback progress for resuming.
- **`favorites`**: `integer`, format: `int32`, readOnly

  Output only. Works marked as favorites.
- **`local`**: `integer`, format: `int32`, readOnly

  Output only. Works with at least one present local folder observation.
- **`needsMatch`**: `integer`, format: `int32`, readOnly

  Output only. Works with no linked external catalog snapshot yet.
- **`online`**: `integer`, format: `int32`, readOnly

  Output only. Works observed on at least one online account connection.

**Example:**

```json
{
  "all": 1,
  "continueListening": 1,
  "local": 1,
  "online": 1,
  "needsMatch": 1,
  "favorites": 1
}
```
