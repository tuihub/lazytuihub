# POST /api/v1/plugins/{plugin}:disablePlugin

- **Method:** `POST`
- **Path:** `/api/v1/plugins/{plugin}:disablePlugin`
- **Operation ID:** `ControlService_DisablePlugin`
- **Tags:** ControlService

Marks a plugin as disabled in workspace state. The change takes effect
after the host restarts.

## Effective servers

- `/`

## Path parameters

- **`plugin` (required)**: `string`

  The plugin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [DisablePluginRequest](../models/DisablePluginRequest.md)

Request for DisablePlugin.

- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [DisablePluginResponse](../models/DisablePluginResponse.md)

Response for DisablePlugin.

- **`enabled`**: `boolean`, readOnly

  Output only. Persisted enabled state of the plugin.
- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the updated plugin.
- **`restartRequired`**: `boolean`, readOnly

  Output only. Whether a host restart is required for activation changes.
