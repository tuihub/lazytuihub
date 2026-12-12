# PluginTaskView

**Type:** `object`

Runtime readiness status of a plugin-declared task.

- **`detail`**: `string`, readOnly

  Output only. Optional diagnostic explaining why the task is unavailable.
- **`pluginId`**: `string`, readOnly

  Output only. Owning plugin identifier.
- **`state`**: `string`, readOnly

  Output only. Readiness state such as `ready` or `blocked`.
- **`taskId`**: `string`, readOnly

  Output only. Task identifier declared by the plugin.
- **`workflows`**: `array of string`, readOnly

  Output only. Workflow names referenced by this task.

**Example:**

```json
{
  "pluginId": "",
  "taskId": "",
  "state": "",
  "detail": "",
  "workflows": [
    ""
  ]
}
```
