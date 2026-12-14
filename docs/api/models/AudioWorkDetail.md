# AudioWorkDetail

**Type:** `object`

Complete view of one audio work.

- **`attachments`**: array of [AudioAttachmentView](../models/AudioAttachmentView.md), readOnly

  Output only. Companion scripts, booklets, and image attachments.
- **`canEdit`**: `boolean`, readOnly

  Output only. Whether the caller may edit this work.
- **`catalogLinks`**: array of [AudioCatalogLinkView](../models/AudioCatalogLinkView.md), readOnly

  Output only. Linked external catalog sources.
- **`notes`**: `string`, readOnly

  Output only. Synopsis or personal notes.
- **`observations`**: array of [AudioWorkObservationView](../models/AudioWorkObservationView.md), readOnly

  Output only. Local folder and online account observations for this work.
- **`overriddenFields`**: `array of string`, readOnly

  Output only. Field keys locked by explicit user overrides.
- **`rootPath`**: `string`, readOnly

  Output only. Primary local root folder path on disk, if present locally.
- **`summary`**: [AudioWorkSummary](../models/AudioWorkSummary.md), readOnly

  Output only. Summary fields of the work.
- **`tracks`**: array of [AudioTrackView](../models/AudioTrackView.md), readOnly

  Output only. All tracks across all variants and discs.
- **`variants`**: array of [AudioVariantView](../models/AudioVariantView.md), readOnly

  Output only. Switchable format or edition variants of this work.

**Example:**

```json
{
  "summary": {},
  "notes": "",
  "rootPath": "",
  "canEdit": true,
  "variants": [
    {}
  ],
  "tracks": [
    {}
  ],
  "attachments": [
    {}
  ],
  "catalogLinks": [
    {}
  ],
  "observations": [
    {}
  ],
  "overriddenFields": [
    ""
  ]
}
```
