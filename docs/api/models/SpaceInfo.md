# SpaceInfo

**Type:** `object`

Summary of a workspace data space accessible to the caller.

- **`canManage`**: `boolean`, readOnly

  Output only. Whether the caller holds `Manage` access on this space.
- **`defaultSpace`**: `boolean`, readOnly

  Output only. Whether this space is the caller's default workspace space.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable display name of the workspace data space.
- **`shared`**: `boolean`, readOnly

  Output only. Whether this space is a shared space without a single owner
  principal.
- **`spaceId`**: `string`, readOnly

  Output only. Stable workspace space identifier used in
  `X-LazyTuiHub-Space` and resource URIs (`lazytuihub://<space>`).

**Example:**

```json
{
  "spaceId": "",
  "displayName": "",
  "defaultSpace": true,
  "canManage": true,
  "shared": true
}
```
