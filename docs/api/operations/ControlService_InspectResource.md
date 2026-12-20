# GET /api/v1/resources:inspectResource

- **Method:** `GET`
- **Path:** `/api/v1/resources:inspectResource`
- **Operation ID:** `ControlService_InspectResource`
- **Tags:** ControlService

Inspects a LazyTuiHub resource URI for developer diagnostics, returning
reflected owning node metadata, effective permissions, covering grants,
resolved deep-link path, and related capability groups.

## Effective servers

- `/`

## Query parameters

- **`uri`**: `string`

  Required. Canonical or deep-link LazyTuiHub URI to inspect.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectResourceResponse](../models/InspectResourceResponse.md)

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
