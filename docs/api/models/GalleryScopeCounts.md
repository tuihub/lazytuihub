# GalleryScopeCounts

**Type:** `object`

Gallery item counts grouped by core mechanism scope.

- **`all`**: `integer`, format: `int32`, readOnly

  Output only. Total items visible to the caller.
- **`favorites`**: `integer`, format: `int32`, readOnly

  Output only. Items marked as favorites.
- **`local`**: `integer`, format: `int32`, readOnly

  Output only. Items with at least one present local file observation.
- **`needsMatch`**: `integer`, format: `int32`, readOnly

  Output only. Items with no linked external catalog snapshot yet.
- **`online`**: `integer`, format: `int32`, readOnly

  Output only. Items observed on at least one online account connection.
- **`sets`**: `integer`, format: `int32`, readOnly

  Output only. Multi-page artwork sets containing two or more pages.

**Example:**

```json
{
  "all": 1,
  "local": 1,
  "online": 1,
  "sets": 1,
  "needsMatch": 1,
  "favorites": 1
}
```
