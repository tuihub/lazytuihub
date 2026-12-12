# GameShelfItem

**Type:** `object`

Summary card or table row representing one game on the library shelf.

- **`accountCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of online account holdings for this game.
- **`aliases`**: `array of string`, readOnly

  Output only. Alternative titles associated with the game.
- **`categories`**: `array of string`, readOnly

  Output only. User-assigned categories for this game.
- **`coverUri`**: `string`, readOnly

  Output only. Cover artwork URI, if resolved.
- **`developers`**: `string`, readOnly

  Output only. Comma-separated developer credits resolved from metadata.
- **`iconUri`**: `string`, readOnly

  Output only. Small icon URI reported by an account provider, if any.
- **`id`**: `string`, readOnly

  Output only. Unique library game identifier.
- **`installationCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of detected local installations for this game.
- **`lastPlayTime`**: `string`, format: `date-time`, readOnly

  Output only. Most recent recorded play timestamp, if available.
- **`needsMatch`**: `boolean`, readOnly

  Output only. Whether the game has no linked catalog metadata yet.
- **`providers`**: `array of string`, readOnly

  Output only. Catalog providers linked to this game.
- **`released`**: `string`, readOnly

  Output only. Release date text resolved from metadata, if available.
- **`summary`**: `string`, readOnly

  Output only. Short human-readable ownership and installation summary.
- **`title`**: `string`, readOnly

  Output only. Display title of the game.
- **`totalMinutes`**: `string`, readOnly

  Output only. Total recorded playtime across accounts, in minutes.

**Example:**

```json
{
  "id": "",
  "title": "",
  "accountCount": 1,
  "installationCount": 1,
  "coverUri": "",
  "iconUri": "",
  "totalMinutes": "",
  "lastPlayTime": "2000-01-01T00:00:00.000Z",
  "aliases": [
    ""
  ],
  "categories": [
    ""
  ],
  "providers": [
    ""
  ],
  "released": "",
  "developers": "",
  "needsMatch": true,
  "summary": ""
}
```
