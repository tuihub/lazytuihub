# PrimaryNodeInfo

**Type:** `object`

Inventory reported by the primary coordinator node.

- **`exportedOperations`**: `array of string`, readOnly

  Output only. Operations exported for remote invocation.
- **`id`**: `string`, readOnly

  Output only. The primary coordinator instance identifier.
- **`ownedOperations`**: `array of string`, readOnly

  Output only. Registered owner-bound packet operations on the primary node.
- **`repeatableOperations`**: `array of string`, readOnly

  Output only. Registered repeatable packet operations on the primary node.
- **`resources`**: `array of string`, readOnly

  Output only. Sorted resource names contributed by the primary node.

**Example:**

```json
{
  "id": "",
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
  ]
}
```
