# ListArticlesResponse

**Type:** `object`

Response for ListArticles.

- **`articles`**: array of [Article](../models/Article.md)

  The articles in this page.
- **`nextPageToken`**: `string`

  A continuation token, or empty at the end of the collection.
- **`totalSize`**: `integer`, format: `int32`

  The number of articles visible to the caller that match the filter.

**Example:**

```json
{
  "articles": [
    {}
  ],
  "totalSize": 1,
  "nextPageToken": ""
}
```
