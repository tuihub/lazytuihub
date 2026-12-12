# InspectLibraryResponse

**Type:** `object`

Response for InspectLibrary.

- **`catalogProviders`**: `array of string`, readOnly

  Output only. Sorted provider identifiers available for catalog search.
- **`categories`**: `array of string`, readOnly

  Output only. Distinct category tags present across the shelf.
- **`editableFields`**: `array of string`, readOnly

  Output only. Metadata field names that accept personal overrides.
- **`offlineCatalogs`**: array of [OfflineCatalogInfo](../models/OfflineCatalogInfo.md), readOnly

  Output only. Status of configured offline SQLite game catalogs.
- **`origins`**: array of [GameOriginView](../models/GameOriginView.md), readOnly

  Output only. Connected accounts and local scan origins visible to the
  caller.
- **`permissions`**: [GamesPermissions](../models/GamesPermissions.md), readOnly

  Output only. Caller permissions within the games plugin.
- **`providerFilters`**: `array of string`, readOnly

  Output only. Distinct provider identifiers present across the shelf.
- **`providers`**: array of [GameProviderInfo](../models/GameProviderInfo.md), readOnly

  Output only. Account providers available for connection.
- **`scanners`**: array of [GameScannerInfo](../models/GameScannerInfo.md), readOnly

  Output only. Local installation scanners registered by the plugin.
- **`scopeCounts`**: [LibraryScopeCounts](../models/LibraryScopeCounts.md), readOnly

  Output only. Item counts broken down by shelf scope filter.

**Example:**

```json
{
  "permissions": {},
  "providers": [
    {}
  ],
  "catalogProviders": [
    ""
  ],
  "offlineCatalogs": [
    {}
  ],
  "scanners": [
    {}
  ],
  "origins": [
    {}
  ],
  "categories": [
    ""
  ],
  "providerFilters": [
    ""
  ],
  "scopeCounts": {},
  "editableFields": [
    ""
  ]
}
```
