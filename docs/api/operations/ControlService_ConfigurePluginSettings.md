# POST /api/v1/plugins/{plugin}:configurePluginSettings

- **Method:** `POST`
- **Path:** `/api/v1/plugins/{plugin}:configurePluginSettings`
- **Operation ID:** `ControlService_ConfigurePluginSettings`
- **Tags:** ControlService

Replaces a plugin's persisted JSON settings object. The change takes effect
after the host restarts.

## Effective servers

- `/`

## Path parameters

- **`plugin` (required)**: `string`

  The plugin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ConfigurePluginSettingsRequest](../models/ConfigurePluginSettingsRequest.md)

Request for ConfigurePluginSettings.

- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.
- **`settingsJson` (required)**: `string`

  Required. Plugin settings encoded as a UTF-8 JSON object string.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ConfigurePluginSettingsResponse](../models/ConfigurePluginSettingsResponse.md)

Response for ConfigurePluginSettings.

- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the updated plugin.
- **`restartRequired`**: `boolean`, readOnly

  Output only. Whether a host restart is required to apply the new settings.
