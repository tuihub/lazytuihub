# InspectAudioResponse

**Type:** `object`

Response for InspectAudio.

- **`accountProviders`**: array of [AudioAccountProviderInfo](../models/AudioAccountProviderInfo.md), readOnly

  Output only. Active online audio account providers.
- **`catalogs`**: array of [AudioCatalogInfo](../models/AudioCatalogInfo.md), readOnly

  Output only. Active metadata catalog providers and availability status.
- **`categories`**: `array of string`, readOnly

  Output only. Distinct open categories across works.
- **`circles`**: `array of string`, readOnly

  Output only. Distinct circles or labels across works.
- **`origins`**: array of [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Configured local folder origins and online account connections.
- **`permissions`**: [AudioPermissions](../models/AudioPermissions.md), readOnly

  Output only. Effective caller permissions within the audio library.
- **`playlists`**: array of [AudioPlaylistInfo](../models/AudioPlaylistInfo.md), readOnly

  Output only. User playlists in this account.
- **`scanners`**: array of [AudioScannerInfo](../models/AudioScannerInfo.md), readOnly

  Output only. Registered local folder scan strategies.
- **`scopeCounts`**: [AudioScopeCounts](../models/AudioScopeCounts.md), readOnly

  Output only. Work counts grouped by core mechanism scope.
- **`tags`**: `array of string`, readOnly

  Output only. Distinct tags across works.
- **`voiceActors`**: `array of string`, readOnly

  Output only. Distinct voice actors across works.

**Example:**

```json
{
  "permissions": {},
  "scanners": [
    {}
  ],
  "origins": [
    {}
  ],
  "catalogs": [
    {}
  ],
  "playlists": [
    {}
  ],
  "scopeCounts": {},
  "circles": [
    ""
  ],
  "voiceActors": [
    ""
  ],
  "tags": [
    ""
  ],
  "categories": [
    ""
  ],
  "accountProviders": [
    {}
  ]
}
```
