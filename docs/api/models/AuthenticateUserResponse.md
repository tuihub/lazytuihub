# AuthenticateUserResponse

**Type:** `object`

Response for AuthenticateUser.

- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time at which the credential expires.
- **`space`**: `string`, readOnly

  Output only. The user's default space ID. Business calls default to this
  space. Use the X-LazyTuiHub-Space header to select another space
  accessible to the user.
- **`token`**: `string`, readOnly

  Output only. Present this credential in the Authorization header as a
  bearer token. RevokeSession invalidates the token before it would expire.

**Example:**

```json
{
  "token": "",
  "space": "",
  "expireTime": "2000-01-01T00:00:00.000Z"
}
```
