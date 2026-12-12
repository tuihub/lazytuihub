# GameProviderInfo

**Type:** `object`

Descriptor for a supported game account provider.

- **`autoSync`**: `boolean`, readOnly

  Output only. Whether binding immediately runs an initial library sync.
- **`credentialLabel`**: `string`, readOnly

  Output only. Display label for the credential input field.
- **`id`**: `string`, readOnly

  Output only. Unique provider identifier.
- **`loginUri`**: `string`, readOnly

  Output only. External provider page URI for signing in or generating a
  token.
- **`usesToken`**: `boolean`, readOnly

  Output only. Whether connecting accepts a user-supplied personal token.

**Example:**

```json
{
  "id": "",
  "usesToken": true,
  "autoSync": true,
  "credentialLabel": "",
  "loginUri": ""
}
```
