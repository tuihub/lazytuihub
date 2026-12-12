# ImportCalendarIcsResponse

**Type:** `object`

Response for ImportCalendarIcs.

- **`calendar`**: [Calendar](../models/Calendar.md)

  Updated target calendar metadata.
- **`importedEventCount`**: `integer`, format: `int32`

  Number of newly inserted events.
- **`removedEventCount`**: `integer`, format: `int32`

  Number of events removed when `replace_existing` is true.
- **`updatedEventCount`**: `integer`, format: `int32`

  Number of existing events updated by matching `(ical_uid, recurrence_id)`.

**Example:**

```json
{
  "calendar": {},
  "importedEventCount": 1,
  "updatedEventCount": 1,
  "removedEventCount": 1
}
```
