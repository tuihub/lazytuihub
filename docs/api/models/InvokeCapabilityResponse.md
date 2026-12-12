# InvokeCapabilityResponse

**Type:** `object`

Response for InvokeCapability.

- **`notifications`**: `array of string`, readOnly

  Output only. Plain-text notifications emitted during execution.
- **`ok`**: `boolean`, readOnly

  Output only. Whether the capability action succeeded.
- **`outputsJson`**: `array of string`, readOnly

  Output only. Structured output items emitted during execution, each
  serialized as a UTF-8 JSON string.
- **`resultJson`**: `string`, readOnly

  Output only. Return value or failure detail serialized as a UTF-8 JSON
  string.

**Example:**

```json
{
  "ok": true,
  "resultJson": "",
  "outputsJson": [
    ""
  ],
  "notifications": [
    ""
  ]
}
```
