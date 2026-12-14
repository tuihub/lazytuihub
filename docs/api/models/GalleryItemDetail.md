# GalleryItemDetail

**Type:** `object`

Complete details of a gallery item including pages, catalog links, and observations.

- **`accountObservations`**: array of [GalleryAccountObservationView](../models/GalleryAccountObservationView.md), readOnly

  Output only. Online account observations associated with this item.
- **`canEdit`**: `boolean`, readOnly

  Output only. Whether the caller may edit this item.
- **`catalogLinks`**: array of [GalleryCatalogLinkView](../models/GalleryCatalogLinkView.md), readOnly

  Output only. Linked external catalog metadata snapshots.
- **`notes`**: `string`, readOnly

  Output only. Resolved personal notes recorded for this item.
- **`overriddenFields`**: `array of string`, readOnly

  Output only. Field keys locked by explicit user overrides.
- **`pages`**: array of [GalleryAssetView](../models/GalleryAssetView.md), readOnly

  Output only. Ordered local image pages belonging to this item.
- **`summary`**: [GalleryItemSummary](../models/GalleryItemSummary.md), readOnly

  Output only. Summary fields of the gallery item.

**Example:**

```json
{
  "summary": {},
  "notes": "",
  "canEdit": true,
  "pages": [
    {}
  ],
  "catalogLinks": [
    {}
  ],
  "accountObservations": [
    {}
  ],
  "overriddenFields": [
    ""
  ]
}
```
