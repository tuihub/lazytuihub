# GET /api/plugins/lazytuihub.plugin.tuihub.articles/v1/articles

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.articles/v1/articles`
- **Operation ID:** `ArticleService_ListArticles`
- **Tags:** ArticleService

Lists articles by descending publication time, with ingestion order breaking ties through the reading pipeline.
Undated entries follow dated entries.
Pagination is a live keyset traversal, not a snapshot across refreshes or
read-state changes. A token is bound to the filter.

## Effective servers

- `/`

## Query parameters

- **`pageSize`**: `integer`, format: `int32`

  Optional. Number of articles per page. Zero uses 50; negative values return
  INVALID_ARGUMENT. This prototype has no additional maximum.
- **`pageToken`**: `string`

  Optional. An opaque token from a response with the same filter.
- **`filter`**: `string`

  Optional. Combine source or read equality, a quoted literal matching title or
  content, and a publish_time >= quoted RFC 3339 timestamp with AND.
  Combine the two with AND, for example `source = "feeds/abc" AND read = false`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ListArticlesResponse](../models/ListArticlesResponse.md)

Response for ListArticles.

- **`articles`**: array of [Article](../models/Article.md)

  The articles in this page.
- **`nextPageToken`**: `string`

  A continuation token, or empty at the end of the collection.
- **`totalSize`**: `integer`, format: `int32`

  The number of articles visible to the caller that match the filter.
