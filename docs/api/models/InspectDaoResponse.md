# InspectDaoResponse

**Type:** `object`

Response for InspectDao.

- **`cleanupNotice`**: `string`, readOnly

  Output only. Notice describing the scope of shared retention cleanup.
- **`providers`**: array of [DaoPublicationInfo](../models/DaoPublicationInfo.md), readOnly

  Output only. DAO capabilities currently published by active plugins.
- **`requirements`**: array of [DaoPluginRequirementInfo](../models/DaoPluginRequirementInfo.md), readOnly

  Output only. Per-plugin DAO requirements, offers, and activation status.
- **`retention`**: array of [RetentionTargetView](../models/RetentionTargetView.md), readOnly

  Output only. Delegated retention targets managed by the retention runtime.

**Example:**

```json
{
  "cleanupNotice": "",
  "providers": [
    {}
  ],
  "requirements": [
    {}
  ],
  "retention": [
    {}
  ]
}
```
