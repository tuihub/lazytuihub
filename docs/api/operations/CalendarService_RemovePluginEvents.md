# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginEvents:remove

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginEvents:remove`
- **Operation ID:** `CalendarService_RemovePluginEvents`
- **Tags:** CalendarService

Removes one or more plugin-owned events by RFC 5545 UID from a plugin calendar.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RemovePluginEventsRequest](../models/RemovePluginEventsRequest.md)

Request for RemovePluginEvents.

- **`externalCalendarKey` (required)**: `string`

  Required. Stable calendar key within `owner_plugin_id`.
- **`icalUids` (required)**: `array of string`

  Required. RFC 5545 event UIDs to remove from the plugin calendar.
- **`ownerPluginId` (required)**: `string`

  Required. Producing plugin identifier owning the calendar.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RemovePluginEventsResponse](../models/RemovePluginEventsResponse.md)

Response for RemovePluginEvents.

- **`removedEventCount`**: `integer`, format: `int32`

  Number of stored events removed.
