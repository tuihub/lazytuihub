# PATCH /api/plugins/lazytuihub.plugin.tuihub.rss/v1/feeds/{feed}

- **Method:** `PATCH`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.rss/v1/feeds/{feed}`
- **Operation ID:** `RssService_UpdateFeed`
- **Tags:** RssService

Updates a subscription label. Collected articles retain their source identity.

## Effective servers

- `/`

## Path parameters

- **`feed` (required)**: `string`

  The feed id.

## Query parameters

- **`updateMask`**: `string`, format: `field-mask`

  Optional. The fields to update. Only display_name is mutable.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [Feed](../models/Feed.md)

A locally persisted RSS or Atom subscription.

- **`uri` (required)**: `string`

  Required. The absolute HTTP or HTTPS feed URI. Subscribing stores this URI
  without fetching it. Each URI can have one subscription in this workspace.
- **`canManage`**: `boolean`, readOnly

  Output only. Whether the caller can update, refresh or unsubscribe from this feed.
- **`displayName`**: `string`

  Optional. A reader-facing label. An omitted or empty value uses the most
  recently fetched feed title, or the URI host until a title is available.
  A nonempty label remains unchanged when refreshing the subscription.
- **`name`**: `string`

  Identifier. The subscription name, in the form `feeds/{feed}`.

## Responses

### 200 OK

**Content type:** `application/json`

*Schema `Feed` is shown above.*
