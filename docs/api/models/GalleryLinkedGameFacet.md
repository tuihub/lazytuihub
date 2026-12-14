# GalleryLinkedGameFacet

**Type:** `object`

Facet summarizing items linked to a specific game.

- **`gameId`**: `string`, readOnly

  Output only. Game library identifier.
- **`gameTitle`**: `string`, readOnly

  Output only. Cached display title of the linked game.
- **`itemCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of gallery items linked to this game.

**Example:**

```json
{
  "gameId": "",
  "gameTitle": "",
  "itemCount": 1
}
```
