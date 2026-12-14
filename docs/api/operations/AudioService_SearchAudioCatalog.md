# GET /api/plugins/lazytuihub.plugin.tuihub.audio/v1/audioCatalog:search

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/audioCatalog:search`
- **Operation ID:** `AudioService_SearchAudioCatalog`
- **Tags:** AudioService

Searches an active audio metadata catalog provider (for example Bangumi or
MusicBrainz).

## Effective servers

- `/`

## Query parameters

- **`providerId`**: `string`

  Required. Active catalog provider identifier (for example `bangumi`, `musicbrainz`).
- **`query`**: `string`

  Required. Search query string.
- **`pageSize`**: `integer`, format: `int32`

  Optional. Maximum number of candidates to return.
- **`pageToken`**: `string`

  Optional. Page token from a previous search response.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SearchAudioCatalogResponse](../models/SearchAudioCatalogResponse.md)

Response for SearchAudioCatalog.

- **`candidates`**: array of [AudioCatalogCandidate](../models/AudioCatalogCandidate.md), readOnly

  Output only. Matching catalog metadata candidates.
- **`nextPageToken`**: `string`, readOnly

  Output only. Token to retrieve the next page of results, if any.
