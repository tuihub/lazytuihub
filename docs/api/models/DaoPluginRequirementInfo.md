# DaoPluginRequirementInfo

**Type:** `object`

Summary of one plugin's DAO requirements, offers, and activation state.

- **`activation`**: `string`, readOnly

  Output only. Current plugin activation state.
- **`daoOffers`**: array of [DaoCapabilityInfo](../models/DaoCapabilityInfo.md), readOnly

  Output only. DAO capabilities offered by the plugin.
- **`daoRequirements`**: array of [DaoRequirementInfo](../models/DaoRequirementInfo.md), readOnly

  Output only. DAO capabilities required by the plugin.
- **`plugin`**: `string`, readOnly

  Output only. Plugin identifier.
- **`reason`**: `string`, readOnly

  Output only. Diagnostic message explaining blocked or failed state, if any.

**Example:**

```json
{
  "plugin": "",
  "daoRequirements": [
    {}
  ],
  "daoOffers": [
    {}
  ],
  "activation": "",
  "reason": ""
}
```
