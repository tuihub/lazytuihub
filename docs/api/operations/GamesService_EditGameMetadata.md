# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:editGameMetadata

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:editGameMetadata`
- **Operation ID:** `GamesService_EditGameMetadata`
- **Tags:** GamesService

Updates personal title, category tags, and metadata field overrides for a
game and returns the updated game details.

## Effective servers

- `/`

## Path parameters

- **`game` (required)**: `string`

  The game id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [EditGameMetadataRequest](../models/EditGameMetadataRequest.md)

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

## Responses

### 200 OK

**Content type:** `application/json`

schema: [EditGameMetadataResponse](../models/EditGameMetadataResponse.md)

Response for EditGameMetadata.

- **`game`**: [GameDetail](../models/GameDetail.md), readOnly

  Output only. Updated game details after applying edits.
