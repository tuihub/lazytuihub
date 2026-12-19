# ClientAuthDescriptorInfo

**Type:** `object`

Describes how clients should initiate authentication with the active host.

- **`displayName`**: `string`, readOnly

  Output only. Human-readable label for the authentication provider.
- **`loginUri`**: `string`, readOnly

  Output only. Optional external sign-in URI when `mode` is `redirect`.
- **`mode`**: `string`, readOnly

  Output only. Client sign-in flow: `none`, `form`, or `redirect`.
- **`providerId`**: `string`, readOnly

  Output only. Identifier of the primary authentication provider.

**Example:**

```json
{
  "mode": "",
  "providerId": "",
  "displayName": "",
  "loginUri": ""
}
```
