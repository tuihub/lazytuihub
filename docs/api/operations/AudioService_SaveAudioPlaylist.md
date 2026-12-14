# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/playlists:saveAudioPlaylist

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/playlists:saveAudioPlaylist`
- **Operation ID:** `AudioService_SaveAudioPlaylist`
- **Tags:** AudioService

Creates or updates a user audio playlist.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SaveAudioPlaylistRequest](../models/SaveAudioPlaylistRequest.md)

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

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SaveAudioPlaylistResponse](../models/SaveAudioPlaylistResponse.md)

Response for SaveAudioPlaylist.

- **`playlist`**: [AudioPlaylistInfo](../models/AudioPlaylistInfo.md), readOnly

  Output only. Created or updated playlist metadata.
