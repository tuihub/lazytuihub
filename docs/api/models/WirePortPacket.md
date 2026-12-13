# WirePortPacket

**Type:** `object`

A typed UTF-8 JSON packet bound to a named node port.

- **`packet`**: `string`, format: `bytes`

  Optional. UTF-8 JSON packet containing a typed value and optional data reference.
- **`port`**: `string`

  Optional. Port name declared on the node descriptor.

**Example:**

```json
{
  "port": "",
  "packet": ""
}
```
