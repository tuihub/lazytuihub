# GET /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/gallery:inspect

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/gallery:inspect`
- **Operation ID:** `GalleryService_InspectGallery`
- **Tags:** GalleryService

Returns permissions, registered scanners, connections, active account
providers and catalogs, scope counts, and filter facets for the gallery.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectGalleryResponse](../models/InspectGalleryResponse.md)

Response for InspectGallery.

- **`accountProviders`**: array of [GalleryAccountProviderInfo](../models/GalleryAccountProviderInfo.md), readOnly

  Output only. Active online account providers contributed by extension plugins.
- **`catalogs`**: array of [GalleryCatalogInfo](../models/GalleryCatalogInfo.md), readOnly

  Output only. Active catalog metadata providers contributed by extension plugins.
- **`categories`**: `array of string`, readOnly

  Output only. Distinct open categories present across items.
- **`creators`**: `array of string`, readOnly

  Output only. Distinct creator names present across items.
- **`linkedGames`**: array of [GalleryLinkedGameFacet](../models/GalleryLinkedGameFacet.md), readOnly

  Output only. Distinct linked games present across items.
- **`origins`**: array of [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Configured local folder origins and online account connections.
- **`permissions`**: [GalleryPermissions](../models/GalleryPermissions.md), readOnly

  Output only. Effective caller permissions within the gallery.
- **`scanners`**: array of [GalleryScannerInfo](../models/GalleryScannerInfo.md), readOnly

  Output only. Registered local folder scanners (core + active extensions).
- **`scopeCounts`**: [GalleryScopeCounts](../models/GalleryScopeCounts.md), readOnly

  Output only. Item counts broken down by mechanism scope.
- **`tags`**: `array of string`, readOnly

  Output only. Distinct user and catalog tags present across items.
