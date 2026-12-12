# GameActivity

**Type:** `object`

Playtime statistics reported by an account provider for one game.

- **`iconUri`**: `string`, readOnly

  Output only. Small icon URI reported by the provider, if any.
- **`lastPlayTime`**: `string`, format: `date-time`, readOnly

  Output only. Most recent play timestamp, if reported.
- **`platformMinutes`**: `object`, readOnly

  Output only. Playtime breakdown in minutes keyed by platform name.

  **Additional properties:**

  `string`
- **`recentMinutes`**: `string`, readOnly

  Output only. Recent playtime in minutes, if reported.
- **`totalMinutes`**: `string`, readOnly

  Output only. Cumulative playtime in minutes, if reported.

**Example:**

```json
{
  "totalMinutes": "",
  "recentMinutes": "",
  "lastPlayTime": "2000-01-01T00:00:00.000Z",
  "platformMinutes": {
    "additionalProperty": ""
  },
  "iconUri": ""
}
```
