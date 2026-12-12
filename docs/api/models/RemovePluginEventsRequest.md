# RemovePluginEventsRequest

**Type:** `object`

Request for RemovePluginEvents.

- **`externalCalendarKey` (required)**: `string`

  Required. Stable calendar key within `owner_plugin_id`.
- **`icalUids` (required)**: `array of string`

  Required. RFC 5545 event UIDs to remove from the plugin calendar.
- **`ownerPluginId` (required)**: `string`

  Required. Producing plugin identifier owning the calendar.

**Example:**

```json
{
  "ownerPluginId": "",
  "externalCalendarKey": "",
  "icalUids": [
    ""
  ]
}
```
