# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/playlists/{playlist}:removeAudioPlaylist

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/playlists/{playlist}:removeAudioPlaylist`
- **Operation ID:** `AudioService_RemoveAudioPlaylist`
- **Tags:** AudioService

Removes a user audio playlist.

## Effective servers

- `/`

## Path parameters

- **`playlist` (required)**: `string`

  The playlist id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RemoveAudioPlaylistRequest](../models/RemoveAudioPlaylistRequest.md)

Request for RemoveAudioPlaylist.

- **`playlist` (required)**: `string`

  Required. Playlist resource name (`playlists/{playlist_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RemoveAudioPlaylistResponse](../models/RemoveAudioPlaylistResponse.md)

Response for RemoveAudioPlaylist.

- **`playlistId`**: `string`, readOnly

  Output only. Identifier of the removed playlist.
