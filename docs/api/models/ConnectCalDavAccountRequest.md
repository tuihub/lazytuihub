# ConnectCalDavAccountRequest

**Type:** `object`

Request for ConnectCalDavAccount.

- **`secret` (required)**: `string`

  Required. Password, app-specific password, or Bearer token. Encrypted at rest and never returned.
- **`serverUri` (required)**: `string`

  Required. CalDAV server base URL, principal URL, or direct calendar collection URL.
- **`authMode`**: `string`, format: `enum`, possible values: `"CAL_DAV_AUTH_MODE_UNSPECIFIED", "CAL_DAV_AUTH_MODE_BASIC", "CAL_DAV_AUTH_MODE_BEARER"`

  Optional. Authentication mode (`BASIC` or `BEARER`). Defaults to `BASIC`.
- **`displayName`**: `string`

  Optional. User-visible label for this CalDAV connection.
- **`username`**: `string`

  Optional. Username for HTTP Basic authentication.

**Example:**

```json
{
  "serverUri": "",
  "authMode": "CAL_DAV_AUTH_MODE_UNSPECIFIED",
  "username": "",
  "secret": "",
  "displayName": ""
}
```
