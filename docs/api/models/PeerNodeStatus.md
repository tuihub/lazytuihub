# PeerNodeStatus

**Type:** `object`

Probe result and inventory for one configured remote worker peer.

- **`endpoint`**: `string`, readOnly

  Output only. Configured endpoint address for this peer worker.
- **`error`**: `string`, readOnly

  Output only. Diagnostic message when the peer probe failed or timed out.
- **`exportedOperations`**: `array of string`, readOnly

  Output only. All packet operations exported by the peer.
- **`id`**: `string`, readOnly

  Output only. Instance identifier reported by the peer when online.
- **`online`**: `boolean`, readOnly

  Output only. Whether the peer responded to the probe.
- **`ownedOperations`**: `array of string`, readOnly

  Output only. Owner-bound packet operations exported by the peer.
- **`repeatableOperations`**: `array of string`, readOnly

  Output only. Repeatable packet operations exported by the peer.
- **`resources`**: `array of string`, readOnly

  Output only. Sorted resource names advertised by the peer.

**Example:**

```json
{
  "endpoint": "",
  "id": "",
  "online": true,
  "resources": [
    ""
  ],
  "repeatableOperations": [
    ""
  ],
  "ownedOperations": [
    ""
  ],
  "exportedOperations": [
    ""
  ],
  "error": ""
}
```
