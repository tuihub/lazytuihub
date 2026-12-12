# SummarizeChronicleResponse

**Type:** `object`

Response for SummarizeChronicle.

- **`dayBuckets`**: array of [ChronicleDayBucket](../models/ChronicleDayBucket.md)

  Non-empty per-day activity buckets sorted by ascending `date`.
- **`highlights`**: array of [CalendarOccurrence](../models/CalendarOccurrence.md)

  Highlighted milestone and record occurrences sorted newest first.
- **`totals`**: [ChronicleTotals](../models/ChronicleTotals.md)

  Aggregated counts across the requested range.
- **`truncated`**: `boolean`

  Whether underlying occurrence expansion hit the 5,000 occurrence safety cap.

**Example:**

```json
{
  "dayBuckets": [
    {}
  ],
  "totals": {},
  "highlights": [
    {}
  ],
  "truncated": true
}
```
