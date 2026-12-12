# InvokePluginHookRequest

**Type:** `object`

Request for InvokePluginHook.

- **`hook` (required)**: `string`

  Required. Lifecycle hook name to invoke, either `cleanup` or `uninstall`.
- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.

**Example:**

```json
{
  "plugin": "",
  "hook": ""
}
```
