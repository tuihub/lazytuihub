# GalleryObservationView

**Type:** `object`

Physical file sighting for one gallery image asset.

- **`device`**: `string`, readOnly

  Output only. Device name where the file was scanned.
- **`externalId`**: `string`, readOnly

  Output only. Optional provider-scoped external identifier from probe.
- **`originId`**: `string`, readOnly

  Output only. Connection identifier that observed this file.
- **`path`**: `string`, readOnly

  Output only. Absolute file path on disk.
- **`present`**: `boolean`, readOnly

  Output only. Whether the file was present during the most recent scan.
- **`provider`**: `string`, readOnly

  Output only. Optional extension probe provider identifier.

**Example:**

```json
{
  "originId": "",
  "device": "",
  "path": "",
  "present": true,
  "provider": "",
  "externalId": ""
}
```
