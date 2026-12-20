# POST /api/v1/plugins/{plugin}:removePluginData

- **Method:** `POST`
- **Path:** `/api/v1/plugins/{plugin}:removePluginData`
- **Operation ID:** `ControlService_RemovePluginData`
- **Tags:** ControlService

Removes a plugin's isolated stored data without modifying plugin binaries,
enabled state, or saved catalog metadata.

## Effective servers

- `/`

## Path parameters

- **`plugin` (required)**: `string`

  The plugin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RemovePluginDataRequest](../models/RemovePluginDataRequest.md)

Request for RemovePluginData.

- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RemovePluginDataResponse](../models/RemovePluginDataResponse.md)

Response for RemovePluginData.

- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the plugin whose data storage was targeted.
- **`removed`**: `boolean`, readOnly

  Output only. Whether any stored plugin data existed and was removed.
