# POST /api/v1/plugins/{plugin}:enablePlugin

- **Method:** `POST`
- **Path:** `/api/v1/plugins/{plugin}:enablePlugin`
- **Operation ID:** `ControlService_EnablePlugin`
- **Tags:** ControlService

Marks a plugin as enabled in workspace state. The change takes effect after
the host restarts.

## Effective servers

- `/`

## Path parameters

- **`plugin` (required)**: `string`

  The plugin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [EnablePluginRequest](../models/EnablePluginRequest.md)

Request for EnablePlugin.

- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [EnablePluginResponse](../models/EnablePluginResponse.md)

Response for EnablePlugin.

- **`enabled`**: `boolean`, readOnly

  Output only. Persisted enabled state of the plugin.
- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the updated plugin.
- **`restartRequired`**: `boolean`, readOnly

  Output only. Whether a host restart is required for activation changes.
