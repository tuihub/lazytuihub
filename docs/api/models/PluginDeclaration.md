# PluginDeclaration

**Type:** `object`

Contributions last declared by a plugin.

- **`commands`**: `array of string`, readOnly

  Output only. Interactive capability group names declared by this plugin.
- **`dataTypes`**: `array of string`, readOnly

  Output only. Logical data types declared by this plugin.
- **`nodes`**: array of [DeclaredNodeSummary](../models/DeclaredNodeSummary.md), readOnly

  Output only. Workflow node types declared by this plugin.
- **`pages`**: array of [DeclaredPageSummary](../models/DeclaredPageSummary.md), readOnly

  Output only. Web UI pages declared by this plugin.
- **`tasks`**: array of [DeclaredTaskSummary](../models/DeclaredTaskSummary.md), readOnly

  Output only. Background or scheduled tasks declared by this plugin.

**Example:**

```json
{
  "nodes": [
    {}
  ],
  "dataTypes": [
    ""
  ],
  "commands": [
    ""
  ],
  "tasks": [
    {}
  ],
  "pages": [
    {}
  ]
}
```
