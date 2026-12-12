# CapabilityActionInfo

**Type:** `object`

Descriptor for one invocable interactive capability action.

- **`action`**: `string`, readOnly

  Output only. Action identifier within its capability group.
- **`dataLossNotice`**: `string`, readOnly

  Output only. Optional warning shown before invoking a destructive action.
- **`description`**: `string`, readOnly

  Output only. Human-readable summary of what the action does.
- **`parameters`**: array of [CapabilityParameterInfo](../models/CapabilityParameterInfo.md), readOnly

  Output only. Input parameters accepted by this action.

**Example:**

```json
{
  "action": "",
  "description": "",
  "dataLossNotice": "",
  "parameters": [
    {}
  ]
}
```
