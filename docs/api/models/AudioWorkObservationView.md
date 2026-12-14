# AudioWorkObservationView

**Type:** `object`

One local folder or online account observation for an audio work.

- **`connectionId`**: `string`, readOnly

  Output only. Owning connection identifier.
- **`externalId`**: `string`, readOnly

  Output only. External identifier observed for this work.
- **`label`**: `string`, readOnly

  Output only. Display label of the owning connection.
- **`local`**: `boolean`, readOnly

  Output only. True for local folder sightings; false for online accounts.
- **`present`**: `boolean`, readOnly

  Output only. Whether the work was present during the most recent scan or sync.
- **`provider`**: `string`, readOnly

  Output only. Probe or account provider identifier.
- **`rootPath`**: `string`, readOnly

  Output only. Local root path or remote canonical source URL.
- **`status`**: `string`, readOnly

  Output only. Observation status (for example `local`, `Collected`, `Listening`).

**Example:**

```json
{
  "connectionId": "",
  "local": true,
  "provider": "",
  "externalId": "",
  "rootPath": "",
  "status": "",
  "label": "",
  "present": true
}
```
