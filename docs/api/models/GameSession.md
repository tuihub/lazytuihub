# GameSession

**Type:** `object`

A single recorded play session for a game.

- **`device`**: `string`, readOnly

  Output only. Device name where the session occurred.
- **`duration`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Elapsed duration of the play session.
- **`startTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp when the play session started.

**Example:**

```json
{
  "device": "",
  "startTime": "2000-01-01T00:00:00.000Z",
  "duration": ""
}
```
