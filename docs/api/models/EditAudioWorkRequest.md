# EditAudioWorkRequest

**Type:** `object`

Request for EditAudioWork.

- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).
- **`altTitle`**: `string`

  Optional. Updated alternative title override.
- **`category`**: `string`

  Optional. Updated open category override.
- **`circle`**: `string`

  Optional. Updated circle or label name override.
- **`composer`**: `string`

  Optional. Updated composer or artist credit override.
- **`favorite`**: `boolean`

  Optional. Updated favorite flag.
- **`gameId`**: `string`

  Optional. Linked game identifier.
- **`gameTitle`**: `string`

  Optional. Linked game display title.
- **`notes`**: `string`

  Optional. Updated synopsis or personal notes override.
- **`preferredVariant`**: `string`

  Optional. Updated preferred variant key.
- **`rating`**: `integer`, format: `int32`

  Optional. Updated user rating from 0 to 5.
- **`releaseCode`**: `string`

  Optional. Updated release code override.
- **`released`**: `string`

  Optional. Updated release date text override.
- **`tags`**: `array of string`

  Optional. Replacement tag list when `update_tags` is true.
- **`title`**: `string`

  Optional. Updated display title override.
- **`updateGameLink`**: `boolean`

  Optional. Whether to replace the linked game fields.
- **`updateTags`**: `boolean`

  Optional. Whether to replace the tags list.
- **`updateVoiceActors`**: `boolean`

  Optional. Whether to replace the voice actors list.
- **`voiceActors`**: `array of string`

  Optional. Replacement voice actors list when `update_voice_actors` is true.

**Example:**

```json
{
  "work": "",
  "title": "",
  "altTitle": "",
  "category": "",
  "releaseCode": "",
  "circle": "",
  "composer": "",
  "released": "",
  "voiceActors": [
    ""
  ],
  "updateVoiceActors": true,
  "tags": [
    ""
  ],
  "updateTags": true,
  "favorite": true,
  "rating": 1,
  "preferredVariant": "",
  "notes": "",
  "updateGameLink": true,
  "gameId": "",
  "gameTitle": ""
}
```
