# ReflectedResourceNodeSummary

**Type:** `object`

Reflected owning resource node metadata discovered in developer diagnostics.

- **`member`**: `string`, readOnly

  Output only. Field, property, or link identifier holding the reflected node.
- **`ownerPluginId`**: `string`, readOnly

  Output only. Owning plugin identifier, if owned by a plugin.
- **`scope`**: `string`, readOnly

  Output only. Scope: `space` or `global`.
- **`sourceType`**: `string`, readOnly

  Output only. CLR type declaring or holding the reflected node.
- **`templatePath`**: `string`, readOnly

  Output only. Template path after the authority segment.

**Example:**

```json
{
  "templatePath": "",
  "scope": "",
  "ownerPluginId": "",
  "sourceType": "",
  "member": ""
}
```
