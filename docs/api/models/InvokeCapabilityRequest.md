# InvokeCapabilityRequest

**Type:** `object`

Request for InvokeCapability.

- **`action` (required)**: `string`

  Required. Capability action name to invoke.
- **`group` (required)**: `string`

  Required. Capability group name containing the target action.
- **`argumentsJson`**: `object`

  Optional. Map from parameter name to its JSON-encoded argument value.

  **Additional properties:**

  `string`
- **`secrets`**: `object`

  Optional. Map from secret parameter name to its raw secret value.

  **Additional properties:**

  `string`

**Example:**

```json
{
  "group": "",
  "action": "",
  "argumentsJson": {
    "additionalProperty": ""
  },
  "secrets": {
    "additionalProperty": ""
  }
}
```
