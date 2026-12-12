# CapabilityParameterInfo

**Type:** `object`

Descriptor for one input parameter of an interactive capability action.

- **`choices`**: `array of string`, readOnly

  Output only. Allowed enum names when `kind` is `enum`.
- **`defaultValueJson`**: `string`, readOnly

  Output only. Default value serialized as a UTF-8 JSON literal, if present.
- **`kind`**: `string`, readOnly

  Output only. Input widget kind: `text`, `number`, `boolean`, `enum`, or
  `secret`.
- **`optional`**: `boolean`, readOnly

  Output only. Whether the parameter may be omitted.
- **`parameter`**: `string`, readOnly

  Output only. Parameter identifier used as the key when invoking the action.
- **`valueType`**: `string`, readOnly

  Output only. Underlying CLR value type name.

**Example:**

```json
{
  "parameter": "",
  "kind": "",
  "optional": true,
  "defaultValueJson": "",
  "choices": [
    ""
  ],
  "valueType": ""
}
```
