# WorkflowNodeProgress

**Type:** `object`

A single node lifecycle progress event recorded during workflow execution.

- **`detail`**: `string`, readOnly

  Output only. Optional human-readable diagnostic detail.
- **`instance`**: `string`, readOnly

  Output only. Execution instance that processed this node step.
- **`messageKey`**: `string`, readOnly

  Output only. Correlation key for synchronized messages, if applicable.
- **`missingPorts`**: `array of string`, readOnly

  Output only. Input port names still awaiting data, if any.
- **`nodeId`**: `string`, readOnly

  Output only. Node identifier that produced this progress event.
- **`reference`**: [WorkflowDataReference](../models/WorkflowDataReference.md), readOnly

  Output only. Data reference associated with the event, if any.
- **`state`**: `string`, readOnly

  Output only. Execution state reported by the node.

**Example:**

```json
{
  "nodeId": "",
  "state": "",
  "messageKey": "",
  "missingPorts": [
    ""
  ],
  "instance": "",
  "reference": {},
  "detail": ""
}
```
