# PluginDeclaration

**Type:** `object`

Contributions last declared by a plugin.

- **`commands`**: `array of string`, readOnly

  Output only. Interactive capability group names declared by this plugin.
- **`daoOffers`**: array of [DaoCapabilityInfo](../models/DaoCapabilityInfo.md), readOnly

  Output only. DAO capabilities offered by this plugin.
- **`daoRequirements`**: array of [DaoRequirementInfo](../models/DaoRequirementInfo.md), readOnly

  Output only. DAO capabilities required by this plugin.
- **`dataTypes`**: `array of string`, readOnly

  Output only. Logical data types declared by this plugin.
- **`hasCleanup`**: `boolean`, readOnly

  Output only. Whether the plugin provides a `cleanup` lifecycle hook.
- **`hasUninstall`**: `boolean`, readOnly

  Output only. Whether the plugin provides an `uninstall` lifecycle hook.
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
  "hasCleanup": true,
  "hasUninstall": true,
  "daoOffers": [
    {}
  ],
  "daoRequirements": [
    {}
  ],
  "pages": [
    {}
  ]
}
```
