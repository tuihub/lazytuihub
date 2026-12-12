# ClusterSummary

**Type:** `object`

Compact summary of the primary host's cluster identity and peer count.

- **`id`**: `string`, readOnly

  Output only. The primary coordinator instance identifier.
- **`peerCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of configured remote worker peers.
- **`resources`**: `array of string`, readOnly

  Output only. Sorted resource names advertised by the primary instance.

**Example:**

```json
{
  "id": "",
  "resources": [
    ""
  ],
  "peerCount": 1
}
```
