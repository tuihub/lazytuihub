# InvokePluginHookResponse

**Type:** `object`

Response for InvokePluginHook.

- **`completed`**: `boolean`, readOnly

  Output only. Whether the lifecycle hook completed successfully.
- **`hook`**: `string`, readOnly

  Output only. Lifecycle hook name that was invoked.
- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the plugin whose hook ran.

**Example:**

```json
{
  "pluginId": "",
  "hook": "",
  "completed": true
}
```
