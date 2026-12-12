# GameOriginView

**Type:** `object`

Origin summary enriched with library counts and news availability.

- **`connected`**: `boolean`, readOnly

  Output only. Whether credentials are currently bound and active.
- **`externalId`**: `string`, readOnly

  Output only. Provider-scoped account identifier or scanned root path.
- **`gameCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of games currently linked to this origin.
- **`hasNews`**: `boolean`, readOnly

  Output only. Whether news feeds can be followed for this origin.
- **`id`**: `string`, readOnly

  Output only. Unique origin identifier.
- **`label`**: `string`, readOnly

  Output only. Human-readable display label for the origin.
- **`lastSyncTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp of the last completed sync or scan, if any.
- **`local`**: `boolean`, readOnly

  Output only. Whether this origin represents a local directory scan.
- **`provider`**: `string`, readOnly

  Output only. Owning provider or scanner identifier.
- **`revision`**: `string`, readOnly

  Output only. Monotonic revision number incremented on connection changes.

**Example:**

```json
{
  "id": "",
  "provider": "",
  "externalId": "",
  "label": "",
  "local": true,
  "connected": true,
  "lastSyncTime": "2000-01-01T00:00:00.000Z",
  "revision": "",
  "gameCount": 1,
  "hasNews": true
}
```
