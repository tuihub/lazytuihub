# GameDetail

**Type:** `object`

Complete detail view for a single game in the library.

- **`availability`**: array of [GameAvailability](../models/GameAvailability.md), readOnly

  Output only. Account holdings and local installation observations.
- **`canEdit`**: `boolean`, readOnly

  Output only. Whether the caller has permission to edit this game.
- **`entry`**: [GameEntry](../models/GameEntry.md), readOnly

  Output only. Core library game record.
- **`fields`**: array of [GameFieldView](../models/GameFieldView.md), readOnly

  Output only. Effective metadata fields with provenance labels.
- **`hasNews`**: `boolean`, readOnly

  Output only. Whether active news providers can follow updates for this
  game.
- **`overrides`**: `object`, readOnly

  Output only. Personal metadata overrides keyed by editable field name.

  **Additional properties:**

  `string`
- **`sessions`**: array of [GameSession](../models/GameSession.md), readOnly

  Output only. Recorded local or imported play sessions.
- **`sources`**: array of [GameMetadata](../models/GameMetadata.md), readOnly

  Output only. Linked external or offline catalog metadata records.

**Example:**

```json
{
  "entry": {},
  "canEdit": true,
  "hasNews": true,
  "fields": [
    {}
  ],
  "overrides": {
    "additionalProperty": ""
  },
  "sources": [
    {}
  ],
  "sessions": [
    {}
  ],
  "availability": [
    {}
  ]
}
```
