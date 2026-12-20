# InspectResourceResponse

**Type:** `object`

Response for InspectResource.

- **`authority`**: `string`, readOnly

  Output only. Authority segment (`core` or workspace space identifier).
- **`canonicalUri`**: `string`, readOnly

  Output only. Canonical RFC 3986 resource URI without query or fragment.
- **`coveringGrants`**: array of [ResourceDebugGrantInfo](../models/ResourceDebugGrantInfo.md), readOnly

  Output only. Active grant rules covering this URI.
- **`effectiveMode`**: `string`, readOnly

  Output only. Effective permission mode for the caller on this URI.
- **`matchedNode`**: [ReflectedResourceNodeSummary](../models/ReflectedResourceNodeSummary.md), readOnly

  Output only. Nearest reflected `ResourceNode` covering this URI, if found.
- **`ownerPluginId`**: `string`, readOnly

  Output only. Owning plugin identifier if resolved from a plugin subtree.
- **`pathSegments`**: `array of string`, readOnly

  Output only. Decoded path segments after authority.
- **`relatedCapabilityGroups`**: `array of string`, readOnly

  Output only. Interactive capability groups belonging to `owner_plugin_id`.
- **`remainingSegments`**: `array of string`, readOnly

  Output only. Unmatched trailing segments below `matched_node`.
- **`resolvedViewPath`**: `string`, readOnly

  Output only. Resolved Web UI view path for this URI, if any.
- **`scope`**: `string`, readOnly

  Output only. Scope: `space` or `global`.

**Example:**

```json
{
  "canonicalUri": "",
  "authority": "",
  "pathSegments": [
    ""
  ],
  "scope": "",
  "ownerPluginId": "",
  "matchedNode": {},
  "remainingSegments": [
    ""
  ],
  "effectiveMode": "",
  "coveringGrants": [
    {}
  ],
  "resolvedViewPath": "",
  "relatedCapabilityGroups": [
    ""
  ]
}
```
