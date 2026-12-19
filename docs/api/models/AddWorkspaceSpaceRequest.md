# AddWorkspaceSpaceRequest

**Type:** `object`

Request for AddWorkspaceSpace.

- **`displayName` (required)**: `string`

  Required. Human-readable display name for the new workspace data space.
- **`shared`**: `boolean`

  Optional. When true, creates a shared space without a single owner
  principal.
- **`spaceId`**: `string`

  Optional. Custom lowercase RFC 1034 DNS label identifier for the space.
  Auto-generated when omitted.

**Example:**

```json
{
  "displayName": "",
  "spaceId": "",
  "shared": true
}
```
