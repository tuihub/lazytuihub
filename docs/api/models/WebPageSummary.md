# WebPageSummary

**Type:** `object`

Navigation metadata and asset locations for a declared plugin Web UI page.

- **`entryUri`**: `string`, readOnly

  Output only. Relative URI of the plugin ES module entry bundle, if present.
- **`icon`**: `string`, readOnly

  Output only. Optional icon token for the navigation entry.
- **`id`**: `string`, readOnly

  Output only. The page identifier scoped to the owning plugin.
- **`localizedTitles`**: `object`, readOnly

  Output only. Optional BCP 47 locale-to-title overrides declared by the
  owning plugin.

  **Additional properties:**

  `string`
- **`order`**: `integer`, format: `int32`, readOnly

  Output only. Sort priority used to order navigation entries.
- **`pluginId`**: `string`, readOnly

  Output only. The owning plugin identifier.
- **`styleUri`**: `string`, readOnly

  Output only. Relative URI of the plugin stylesheet bundle, if present.
- **`title`**: `string`, readOnly

  Output only. Display title for the navigation entry.

**Example:**

```json
{
  "pluginId": "",
  "id": "",
  "title": "",
  "icon": "",
  "order": 1,
  "entryUri": "",
  "styleUri": "",
  "localizedTitles": {
    "additionalProperty": ""
  }
}
```
