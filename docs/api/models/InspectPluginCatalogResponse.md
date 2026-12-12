# InspectPluginCatalogResponse

**Type:** `object`

Response for InspectPluginCatalog.

- **`discoveryError`**: `string`, readOnly

  Output only. Discovery error reported while scanning the plugin directory,
  if any.
- **`plugins`**: array of [PluginRecordView](../models/PluginRecordView.md), readOnly

  Output only. Saved plugin catalog records with runtime availability and
  activation status.
- **`tasks`**: array of [PluginTaskView](../models/PluginTaskView.md), readOnly

  Output only. Task views declared by active plugins.

**Example:**

```json
{
  "discoveryError": "",
  "plugins": [
    {}
  ],
  "tasks": [
    {}
  ]
}
```
