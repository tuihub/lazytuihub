# AudioAccountProviderInfo

**Type:** `object`

Descriptor for an online audio account provider.

- **`credentialLabel`**: `string`, readOnly

  Output only. Prompt label describing the credential format.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable provider display name.
- **`id`**: `string`, readOnly

  Output only. Provider identifier (for example `bangumi`, `musicbrainz`).
- **`loginUri`**: `string`, readOnly

  Output only. Official account or token management page URI.
- **`usesToken`**: `boolean`, readOnly

  Output only. Whether connecting requires a token or credential string.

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
