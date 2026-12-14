# GalleryAccountProviderInfo

**Type:** `object`

Descriptor for an online gallery account provider.

- **`credentialLabel`**: `string`, readOnly

  Output only. Prompt label describing the credential format.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable display name.
- **`id`**: `string`, readOnly

  Output only. Provider identifier (for example `danbooru`).
- **`loginUri`**: `string`, readOnly

  Output only. Official account or API-key management page URI.
- **`usesToken`**: `boolean`, readOnly

  Output only. Whether connecting requires an API key or credential string.

**Example:**

```json
{
  "id": "",
  "displayName": "",
  "loginUri": "",
  "usesToken": true,
  "credentialLabel": ""
}
```
