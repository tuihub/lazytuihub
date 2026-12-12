# GET /api/v1/plugins:inspectPluginCatalog

- **Method:** `GET`
- **Path:** `/api/v1/plugins:inspectPluginCatalog`
- **Operation ID:** `ControlService_InspectPluginCatalog`
- **Tags:** ControlService

Returns plugin discovery diagnostics, saved plugin records with activation
status, and active plugin task views.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectPluginCatalogResponse](../models/InspectPluginCatalogResponse.md)

Response for InspectPluginCatalog.

- **`discoveryError`**: `string`, readOnly

  Output only. Discovery error reported while scanning the plugin directory,
  if any.
- **`plugins`**: array of [PluginRecordView](../models/PluginRecordView.md), readOnly

  Output only. Saved plugin catalog records with runtime availability and
  activation status.
- **`tasks`**: array of [PluginTaskView](../models/PluginTaskView.md), readOnly

  Output only. Task views declared by active plugins.
