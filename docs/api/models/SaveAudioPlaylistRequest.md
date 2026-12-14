# SaveAudioPlaylistRequest

**Type:** `object`

Request for SaveAudioPlaylist.

- **`displayName` (required)**: `string`

  Required. Playlist display name.
- **`description`**: `string`

  Optional. Playlist description.
- **`playlistId`**: `string`

  Optional. Existing playlist identifier to update; omit to create a new
  playlist.
- **`trackIds`**: `array of string`

  Optional. Ordered list of track identifiers in this playlist.

**Example:**

```json
{
  "playlistId": "",
  "displayName": "",
  "description": "",
  "trackIds": [
    ""
  ]
}
```
