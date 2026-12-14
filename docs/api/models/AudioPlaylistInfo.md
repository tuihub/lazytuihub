# AudioPlaylistInfo

**Type:** `object`

User-defined ordered playlist of audio track identifiers.

- **`description`**: `string`, readOnly

  Output only. Optional description.
- **`displayName`**: `string`, readOnly

  Output only. Display name of the playlist.
- **`id`**: `string`, readOnly

  Output only. Unique playlist identifier.
- **`trackIds`**: `array of string`, readOnly

  Output only. Ordered track identifiers belonging to this playlist.
- **`updateTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp of last update.

**Example:**

```json
{
  "id": "",
  "displayName": "",
  "description": "",
  "trackIds": [
    ""
  ],
  "updateTime": "2000-01-01T00:00:00.000Z"
}
```
