# Article

**Type:** `object`

An article collected from a source in this workspace.

- **`canChangeReadState`**: `boolean`, readOnly

  Output only. Whether the caller can change the read state.
- **`content`**: `string`, readOnly

  Output only. The entry content or summary. It may contain untrusted HTML;
  a rendering client must sanitize it before displaying it as HTML.
- **`name`**: `string`

  Identifier. The article name, `articles/{article}`.
- **`publishTime`**: `string`, format: `date-time`, readOnly

  Output only. The source publication time, omitted when absent or invalid.
- **`read`**: `boolean`, readOnly

  Output only. Whether the user has marked this article as read.
- **`source`**: `string`, readOnly

  Output only. The source resource name supplied by the producer, such as `feeds/{feed}`.
- **`title`**: `string`, readOnly

  Output only. The source entry title, which can be empty.
- **`uri`**: `string`, readOnly

  Output only. The resolved entry URI, or empty when none was supplied.

**Example:**

```json
{
  "name": "",
  "title": "",
  "uri": "",
  "content": "",
  "publishTime": "2000-01-01T00:00:00.000Z",
  "read": true,
  "source": "",
  "canChangeReadState": true
}
```
