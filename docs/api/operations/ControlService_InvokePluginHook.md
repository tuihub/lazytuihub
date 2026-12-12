# POST /api/v1/plugins/{plugin}:invokePluginHook

- **Method:** `POST`
- **Path:** `/api/v1/plugins/{plugin}:invokePluginHook`
- **Operation ID:** `ControlService_InvokePluginHook`
- **Tags:** ControlService

Invokes an explicit plugin lifecycle hook such as `cleanup` or `uninstall`.

## Effective servers

- `/`

## Path parameters

- **`plugin` (required)**: `string`

  The plugin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [InvokePluginHookRequest](../models/InvokePluginHookRequest.md)

Request for InvokePluginHook.

- **`hook` (required)**: `string`

  Required. Lifecycle hook name to invoke, either `cleanup` or `uninstall`.
- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InvokePluginHookResponse](../models/InvokePluginHookResponse.md)

Response for InvokePluginHook.

- **`completed`**: `boolean`, readOnly

  Output only. Whether the lifecycle hook completed successfully.
- **`hook`**: `string`, readOnly

  Output only. Lifecycle hook name that was invoked.
- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the plugin whose hook ran.
