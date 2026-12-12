# EditGameMetadataRequest

**Type:** `object`

Request for EditGameMetadata.

- **`game` (required)**: `string`

  Required. Game resource path in the form `games/{game}`.
- **`categories`**: `array of string`

  Optional. Replacement category tags applied when `replace_categories` is
  true.
- **`clearFields`**: `array of string`

  Optional. Editable field names whose personal overrides should be removed.
- **`replaceCategories`**: `boolean`

  Optional. When true, replaces the game's category list with `categories`.
- **`setFields`**: `object`

  Optional. Personal field override values keyed by editable field name.

  **Additional properties:**

  `string`
- **`title`**: `string`

  Optional. New display title when updating the title.

**Example:**

```json
{
  "game": "",
  "title": "",
  "replaceCategories": true,
  "categories": [
    ""
  ],
  "setFields": {
    "additionalProperty": ""
  },
  "clearFields": [
    ""
  ]
}
```
