# POST /api/v1/plugins/{plugin}:removePluginMetadata

- **Method:** `POST`
- **Path:** `/api/v1/plugins/{plugin}:removePluginMetadata`
- **Operation ID:** `ControlService_RemovePluginMetadata`
- **Tags:** ControlService

Removes a plugin's saved host catalog metadata without modifying plugin
binaries or stored data.

## Effective servers

- `/`

## Path parameters

- **`plugin` (required)**: `string`

  The plugin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RemovePluginMetadataRequest](../models/RemovePluginMetadataRequest.md)

Request for RemovePluginMetadata.

- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RemovePluginMetadataResponse](../models/RemovePluginMetadataResponse.md)

Response for RemovePluginMetadata.

- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the plugin whose catalog metadata was targeted.
- **`removed`**: `boolean`, readOnly

  Output only. Whether a saved metadata entry existed and was removed.
