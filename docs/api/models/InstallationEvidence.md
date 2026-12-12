# InstallationEvidence

**Type:** `object`

Detection evidence collected by a local installation scanner.

- **`engine`**: `string`, readOnly

  Output only. Detected game engine name, if identified.
- **`entries`**: `array of string`, readOnly

  Output only. Executable or launch entry paths detected in the folder.
- **`hints`**: `object`, readOnly

  Output only. Additional provider or metadata hints extracted from disk.

  **Additional properties:**

  `string`
- **`rule`**: `string`, readOnly

  Output only. Detection rule identifier that matched, if any.
- **`signals`**: `array of string`, readOnly

  Output only. Heuristic signal labels matched during scanning.
- **`store`**: `string`, readOnly

  Output only. Detected storefront name such as `Steam`, if identified.
- **`titleFile`**: `string`, readOnly

  Output only. File that supplied the inferred title, if any.

**Example:**

```json
{
  "store": "",
  "engine": "",
  "signals": [
    ""
  ],
  "entries": [
    ""
  ],
  "titleFile": "",
  "rule": "",
  "hints": {
    "additionalProperty": ""
  }
}
```
