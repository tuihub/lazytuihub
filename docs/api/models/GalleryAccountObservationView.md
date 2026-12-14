# GalleryAccountObservationView

**Type:** `object`

Online account observation for a gallery item.

- **`connectionId`**: `string`, readOnly

  Output only. Account connection identifier.
- **`externalId`**: `string`, readOnly

  Output only. External post or item identifier on the platform.
- **`label`**: `string`, readOnly

  Output only. Display label of the connected account.
- **`present`**: `boolean`, readOnly

  Output only. Whether the item was present during the most recent sync.
- **`provider`**: `string`, readOnly

  Output only. Account provider identifier.
- **`sourceUri`**: `string`, readOnly

  Output only. Canonical platform URL for the observed item.
- **`status`**: `string`, readOnly

  Output only. Platform status (for example `favorite`).

**Example:**

```json
{
  "connectionId": "",
  "provider": "",
  "externalId": "",
  "status": "",
  "label": "",
  "sourceUri": "",
  "present": true
}
```
