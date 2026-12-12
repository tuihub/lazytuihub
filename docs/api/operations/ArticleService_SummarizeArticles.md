# GET /api/plugins/lazytuihub.plugin.tuihub.articles/v1/articles:summarize

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.articles/v1/articles:summarize`
- **Operation ID:** `ArticleService_SummarizeArticles`
- **Tags:** ArticleService

Counts visible articles by source for the caller's workspace.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SummarizeArticlesResponse](../models/SummarizeArticlesResponse.md)

Response for SummarizeArticles.

- **`sourceCounts`**: array of [ArticleSourceCount](../models/ArticleSourceCount.md)

  Counts grouped by source. Sources with no visible articles are omitted.
