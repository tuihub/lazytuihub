# GET /api/plugins/lazytuihub.plugin.tuihub.rss/v1/feeds:checkFeedAccess

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.rss/v1/feeds:checkFeedAccess`
- **Operation ID:** `RssService_CheckFeedAccess`
- **Tags:** RssService

Checks which collection operations the current account may perform.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [CheckFeedAccessResponse](../models/CheckFeedAccessResponse.md)

Response for CheckFeedAccess.

- **`canSubscribe`**: `boolean`

  Whether the caller can add subscriptions to this workspace.
