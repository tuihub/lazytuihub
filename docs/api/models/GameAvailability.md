# GameAvailability

**Type:** `object`

One online holding or local installation observation attached to a game.

- **`activity`**: [GameActivity](../models/GameActivity.md), readOnly

  Output only. Playtime activity associated with this holding, if any.
- **`installation`**: [InstallationEvidence](../models/InstallationEvidence.md), readOnly

  Output only. Installation detection evidence, if scanned locally.
- **`label`**: `string`, readOnly

  Output only. Display label of the origin.
- **`location`**: `string`, readOnly

  Output only. Local filesystem path when this observation is an
  installation.
- **`origin`**: `string`, readOnly

  Output only. Owning connection or local scan origin identifier.
- **`provider`**: `string`, readOnly

  Output only. Provider or scanner identifier.
- **`sourceId`**: `string`, readOnly

  Output only. Provider-scoped game identifier or observation evidence key.
- **`status`**: `string`, readOnly

  Output only. Availability state such as `owned` or `installed`.

**Example:**

```json
{
  "origin": "",
  "provider": "",
  "label": "",
  "sourceId": "",
  "status": "",
  "location": "",
  "activity": {},
  "installation": {}
}
```
