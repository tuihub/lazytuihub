# QueryOccurrencesResponse

**Type:** `object`

Response for QueryOccurrences.

- **`occurrences`**: array of [CalendarOccurrence](../models/CalendarOccurrence.md)

  Expanded occurrences sorted chronologically by start time.
- **`truncated`**: `boolean`

  Whether expansion hit the 5,000 occurrence safety cap and truncated remaining results.

**Example:**

```json
{
  "occurrences": [
    {}
  ],
  "truncated": true
}
```
