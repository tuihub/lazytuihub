# DeclaredPageSummary

**Type:** `object`

Web UI page summary persisted in a plugin declaration.

- **`icon`**: `string`, readOnly

  Output only. Optional icon token.
- **`id`**: `string`, readOnly

  Output only. Page identifier scoped to the owning plugin.
- **`localizedTitles`**: `object`, readOnly

  Output only. Optional BCP 47 locale-to-title overrides declared by the
  owning plugin.

  **Additional properties:**

  `string`
- **`order`**: `integer`, format: `int32`, readOnly

  Output only. Sort priority for navigation ordering.
- **`title`**: `string`, readOnly

  Output only. Human-readable page title.

**Example:**

```json
{
  "id": "",
  "title": "",
  "icon": "",
  "order": 1,
  "localizedTitles": {
    "additionalProperty": ""
  }
}
```
