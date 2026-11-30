# ArticleSourceCount

**Type:** `object`

Article counts for a single origin.

- **`articleCount`**: `integer`, format: `int32`

  Number of visible articles from the origin.
- **`source`**: `string`

  The origin identifier recorded on the articles.
- **`unreadCount`**: `integer`, format: `int32`

  Number of visible unread articles from the origin.

**Example:**

```json
{
  "source": "",
  "articleCount": 1,
  "unreadCount": 1
}
```
