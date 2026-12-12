import type { PluginApiClient } from '@lazytuihub/plugin-contract';
import type {
  CalDavAuthMode,
  CalDavConnectionInfo,
  CalendarEventDetail,
  CalendarEventWriteInput,
  CalendarInfo,
  CalendarOccurrenceItem,
  CalendarSourceKind,
  ChronicleDayBucketItem,
  ChronicleSummaryData,
  CivilDate,
  EventConfirmation,
  EventImportance,
  EventSemanticKind,
  EventTargetReference,
} from './types';

interface RawCivilDate {
  year?: number;
  month?: number;
  day?: number;
}

interface RawTargetReference {
  dataType?: string;
  key?: string;
  routeUri?: string;
}

interface RawCalendar {
  name?: string;
  sourceKind?: string | number;
  displayName?: string;
  localizedTitles?: Record<string, string>;
  description?: string;
  color?: string;
  timeZone?: string;
  visible?: boolean;
  subscriptionUri?: string;
  ownerPluginId?: string;
  externalCalendarKey?: string;
  lastSyncTime?: string;
  lastSyncError?: string;
  eventCount?: number;
  canEditEvents?: boolean;
  canManage?: boolean;
  caldavConnection?: string;
  remoteUri?: string;
}

interface RawCalDavConnection {
  name?: string;
  displayName?: string;
  serverUri?: string;
  calendarHomeUri?: string;
  authMode?: string | number;
  username?: string;
  lastSyncTime?: string;
  lastSyncError?: string;
  calendarCount?: number;
  canManage?: boolean;
}

interface RawCalendarEvent {
  name?: string;
  icalUid?: string;
  recurrenceId?: string;
  summary?: string;
  description?: string;
  location?: string;
  uri?: string;
  allDay?: boolean;
  startTime?: string;
  endTime?: string;
  startDate?: RawCivilDate;
  endDate?: RawCivilDate;
  timeZone?: string;
  recurrenceRule?: string;
  exceptionTimes?: string[];
  confirmation?: string | number;
  categories?: string[];
  priority?: number;
  semanticKind?: string | number;
  importance?: string | number;
  badge?: string;
  ownerPluginId?: string;
  targetReference?: RawTargetReference;
  attributes?: Record<string, string>;
  readOnly?: boolean;
  createTime?: string;
  updateTime?: string;
}

interface RawCalendarOccurrence {
  calendarEvent?: string;
  calendar?: string;
  icalUid?: string;
  summary?: string;
  description?: string;
  location?: string;
  uri?: string;
  calendarColor?: string;
  allDay?: boolean;
  startTime?: string;
  endTime?: string;
  startDate?: RawCivilDate;
  endDate?: RawCivilDate;
  confirmation?: string | number;
  categories?: string[];
  priority?: number;
  semanticKind?: string | number;
  importance?: string | number;
  badge?: string;
  ownerPluginId?: string;
  targetReference?: RawTargetReference;
  attributes?: Record<string, string>;
  readOnly?: boolean;
  recurring?: boolean;
}

interface RawChronicleDayBucket {
  date?: RawCivilDate;
  scheduleCount?: number;
  recordCount?: number;
  milestoneCount?: number;
  highestImportance?: string | number;
}

interface RawChronicleTotals {
  totalCount?: number;
  scheduleCount?: number;
  recordCount?: number;
  milestoneCount?: number;
  lowImportanceCount?: number;
  normalImportanceCount?: number;
  highImportanceCount?: number;
  landmarkImportanceCount?: number;
}

export function extractResourceId(resourceName: string): string {
  const segments = resourceName.split('/').filter(Boolean);
  return segments.length > 0 ? segments[segments.length - 1] : resourceName;
}

export function extractCalendarNameFromEvent(eventName: string): string {
  const parts = eventName.split('/').filter(Boolean);
  if (parts.length >= 2 && parts[0] === 'calendars') {
    return `calendars/${parts[1]}`;
  }
  return '';
}

export function generateUuidV4(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  const bytes = new Uint8Array(16);
  if (typeof crypto !== 'undefined' && typeof crypto.getRandomValues === 'function') {
    crypto.getRandomValues(bytes);
  } else {
    for (let i = 0; i < bytes.length; i += 1) {
      bytes[i] = Math.floor(Math.random() * 256);
    }
  }
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = Array.from(bytes, (b) => b.toString(16).padStart(2, '0'));
  return `${hex.slice(0, 4).join('')}-${hex.slice(4, 6).join('')}-${hex.slice(6, 8).join('')}-${hex.slice(8, 10).join('')}-${hex.slice(10, 16).join('')}`;
}

function normalizeSourceKind(raw: string | number | undefined): CalendarSourceKind {
  switch (raw) {
    case 'LOCAL':
    case 1:
      return 'LOCAL';
    case 'SUBSCRIPTION':
    case 2:
      return 'SUBSCRIPTION';
    case 'PLUGIN':
    case 3:
      return 'PLUGIN';
    case 'CALDAV':
    case 4:
      return 'CALDAV';
    default:
      return 'CALENDAR_SOURCE_KIND_UNSPECIFIED';
  }
}

function normalizeAuthMode(raw: string | number | undefined): CalDavAuthMode {
  if (raw === 'CAL_DAV_AUTH_MODE_BEARER' || raw === 2) {
    return 'CAL_DAV_AUTH_MODE_BEARER';
  }
  return 'CAL_DAV_AUTH_MODE_BASIC';
}

function normalizeConfirmation(raw: string | number | undefined): EventConfirmation {
  if (raw === 'TENTATIVE' || raw === 2) {
    return 'TENTATIVE';
  }
  if (raw === 'CANCELLED' || raw === 3) {
    return 'CANCELLED';
  }
  return 'CONFIRMED';
}

function normalizeSemanticKind(raw: string | number | undefined): EventSemanticKind {
  if (raw === 'RECORD' || raw === 2) {
    return 'RECORD';
  }
  if (raw === 'MILESTONE' || raw === 3) {
    return 'MILESTONE';
  }
  return 'SCHEDULE';
}

function normalizeImportance(raw: string | number | undefined): EventImportance {
  switch (raw) {
    case 'LOW':
    case 1:
      return 'LOW';
    case 'NORMAL':
    case 2:
      return 'NORMAL';
    case 'HIGH':
    case 3:
      return 'HIGH';
    case 'LANDMARK':
    case 4:
      return 'LANDMARK';
    default:
      return 'EVENT_IMPORTANCE_UNSPECIFIED';
  }
}

function normalizeCivilDate(raw: RawCivilDate | undefined): CivilDate | null {
  if (!raw?.year || !raw.month || !raw.day) {
    return null;
  }
  return {
    year: Number(raw.year),
    month: Number(raw.month),
    day: Number(raw.day),
  };
}

function formatDateKey(date: CivilDate): string {
  const y = String(date.year).padStart(4, '0');
  const m = String(date.month).padStart(2, '0');
  const d = String(date.day).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function normalizeStringRecord(raw: Record<string, string> | undefined): Record<string, string> {
  if (!raw || typeof raw !== 'object') {
    return {};
  }
  const result: Record<string, string> = {};
  for (const [key, value] of Object.entries(raw)) {
    if (typeof value === 'string') {
      result[key] = value;
    }
  }
  return result;
}

function normalizeTargetReference(
  raw: RawTargetReference | undefined,
): EventTargetReference | null {
  if (!raw) {
    return null;
  }
  const dataType = raw.dataType ?? '';
  const key = raw.key ?? '';
  const routeUri = raw.routeUri ?? '';
  if (!dataType && !key && !routeUri) {
    return null;
  }
  return { dataType, key, routeUri };
}

function normalizeCalendar(raw: RawCalendar | undefined): CalendarInfo {
  const name = raw?.name ?? '';
  return {
    name,
    id: extractResourceId(name),
    sourceKind: normalizeSourceKind(raw?.sourceKind),
    displayName: raw?.displayName ?? '',
    localizedTitles: normalizeStringRecord(raw?.localizedTitles),
    description: raw?.description ?? '',
    color: raw?.color || '#2563eb',
    timeZone: raw?.timeZone || 'UTC',
    visible: Boolean(raw?.visible),
    subscriptionUri: raw?.subscriptionUri ?? '',
    ownerPluginId: raw?.ownerPluginId ?? '',
    externalCalendarKey: raw?.externalCalendarKey ?? '',
    lastSyncTime: raw?.lastSyncTime || null,
    lastSyncError: raw?.lastSyncError ?? '',
    eventCount: Number(raw?.eventCount ?? 0),
    canEditEvents: Boolean(raw?.canEditEvents),
    canManage: Boolean(raw?.canManage),
    caldavConnection: raw?.caldavConnection ?? '',
    remoteUri: raw?.remoteUri ?? '',
  };
}

function normalizeCalDavConnection(raw: RawCalDavConnection | undefined): CalDavConnectionInfo {
  const name = raw?.name ?? '';
  return {
    name,
    id: extractResourceId(name),
    displayName: raw?.displayName ?? '',
    serverUri: raw?.serverUri ?? '',
    calendarHomeUri: raw?.calendarHomeUri ?? '',
    authMode: normalizeAuthMode(raw?.authMode),
    username: raw?.username ?? '',
    lastSyncTime: raw?.lastSyncTime || null,
    lastSyncError: raw?.lastSyncError ?? '',
    calendarCount: Number(raw?.calendarCount ?? 0),
    canManage: Boolean(raw?.canManage),
  };
}

function normalizeCalendarEvent(raw: RawCalendarEvent | undefined): CalendarEventDetail {
  const name = raw?.name ?? '';
  return {
    name,
    calendarName: extractCalendarNameFromEvent(name),
    id: extractResourceId(name),
    icalUid: raw?.icalUid ?? '',
    recurrenceId: raw?.recurrenceId ?? '',
    summary: raw?.summary ?? '',
    description: raw?.description ?? '',
    location: raw?.location ?? '',
    uri: raw?.uri ?? '',
    allDay: Boolean(raw?.allDay),
    startTime: raw?.startTime || null,
    endTime: raw?.endTime || null,
    startDate: normalizeCivilDate(raw?.startDate),
    endDate: normalizeCivilDate(raw?.endDate),
    timeZone: raw?.timeZone || 'UTC',
    recurrenceRule: raw?.recurrenceRule ?? '',
    exceptionTimes: Array.isArray(raw?.exceptionTimes) ? [...raw.exceptionTimes] : [],
    confirmation: normalizeConfirmation(raw?.confirmation),
    categories: Array.isArray(raw?.categories) ? [...raw.categories] : [],
    priority: Number(raw?.priority ?? 0),
    semanticKind: normalizeSemanticKind(raw?.semanticKind),
    importance: normalizeImportance(raw?.importance),
    badge: raw?.badge ?? '',
    ownerPluginId: raw?.ownerPluginId ?? '',
    targetReference: normalizeTargetReference(raw?.targetReference),
    attributes: normalizeStringRecord(raw?.attributes),
    readOnly: Boolean(raw?.readOnly),
    createTime: raw?.createTime || null,
    updateTime: raw?.updateTime || null,
  };
}

function fallbackCivilDateFromIso(iso: string): CivilDate {
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    const now = new Date();
    return { year: now.getFullYear(), month: now.getMonth() + 1, day: now.getDate() };
  }
  return {
    year: parsed.getFullYear(),
    month: parsed.getMonth() + 1,
    day: parsed.getDate(),
  };
}

function normalizeOccurrence(raw: RawCalendarOccurrence | undefined): CalendarOccurrenceItem {
  const startTime = raw?.startTime ?? '';
  const endTime = raw?.endTime ?? startTime;
  const startDate = normalizeCivilDate(raw?.startDate) ?? fallbackCivilDateFromIso(startTime);
  const endDate = normalizeCivilDate(raw?.endDate) ?? {
    year: startDate.year,
    month: startDate.month,
    day: startDate.day,
  };
  const calendarEvent = raw?.calendarEvent ?? '';
  return {
    occurrenceKey: `${calendarEvent}::${startTime || formatDateKey(startDate)}`,
    calendarEvent,
    calendar: raw?.calendar ?? '',
    icalUid: raw?.icalUid ?? '',
    summary: raw?.summary ?? '',
    description: raw?.description ?? '',
    location: raw?.location ?? '',
    uri: raw?.uri ?? '',
    calendarColor: raw?.calendarColor || '#2563eb',
    allDay: Boolean(raw?.allDay),
    startTime,
    endTime,
    startDate,
    endDate,
    confirmation: normalizeConfirmation(raw?.confirmation),
    categories: Array.isArray(raw?.categories) ? [...raw.categories] : [],
    priority: Number(raw?.priority ?? 0),
    semanticKind: normalizeSemanticKind(raw?.semanticKind),
    importance: normalizeImportance(raw?.importance),
    badge: raw?.badge ?? '',
    ownerPluginId: raw?.ownerPluginId ?? '',
    targetReference: normalizeTargetReference(raw?.targetReference),
    attributes: normalizeStringRecord(raw?.attributes),
    readOnly: Boolean(raw?.readOnly),
    recurring: Boolean(raw?.recurring),
  };
}

function normalizeDayBucket(raw: RawChronicleDayBucket | undefined): ChronicleDayBucketItem | null {
  const date = normalizeCivilDate(raw?.date);
  if (!date) {
    return null;
  }
  const scheduleCount = Number(raw?.scheduleCount ?? 0);
  const recordCount = Number(raw?.recordCount ?? 0);
  const milestoneCount = Number(raw?.milestoneCount ?? 0);
  return {
    date,
    dateKey: formatDateKey(date),
    scheduleCount,
    recordCount,
    milestoneCount,
    totalCount: scheduleCount + recordCount + milestoneCount,
    highestImportance: normalizeImportance(raw?.highestImportance),
  };
}

function jsonRequest(method: 'POST' | 'PATCH', body: unknown, signal?: AbortSignal): RequestInit {
  return {
    method,
    signal,
    body: JSON.stringify(body),
  };
}

function buildEventPayload(input: CalendarEventWriteInput, name?: string): Record<string, unknown> {
  const payload: Record<string, unknown> = {
    summary: input.summary,
    description: input.description,
    location: input.location,
    uri: input.uri,
    allDay: input.allDay,
    timeZone: input.timeZone,
    recurrenceRule: input.recurrenceRule,
    confirmation: input.confirmation,
    categories: [...input.categories],
    semanticKind: input.semanticKind,
    importance: input.importance,
    badge: input.badge,
  };
  if (name) {
    payload.name = name;
  }
  if (input.allDay) {
    payload.startDate = input.startDate;
    payload.endDate = input.endDate;
  } else {
    payload.startTime = input.startTime;
    payload.endTime = input.endTime;
  }
  return payload;
}

export function createCalendarApi(client: PluginApiClient) {
  return {
    async checkAccess(signal?: AbortSignal): Promise<{ canWrite: boolean }> {
      const raw = await client.fetchJson<{ canWrite?: boolean }>(
        'v1/calendars:checkCalendarAccess',
        { signal },
      );
      return { canWrite: Boolean(raw?.canWrite) };
    },

    async listCalendars(signal?: AbortSignal): Promise<CalendarInfo[]> {
      const all: CalendarInfo[] = [];
      let pageToken = '';
      for (let page = 0; page < 20; page += 1) {
        const params = new URLSearchParams({ pageSize: '100' });
        if (pageToken) {
          params.set('pageToken', pageToken);
        }
        const raw = await client.fetchJson<{
          calendars?: RawCalendar[];
          nextPageToken?: string;
        }>(`v1/calendars?${params.toString()}`, { signal });
        for (const item of raw?.calendars ?? []) {
          all.push(normalizeCalendar(item));
        }
        pageToken = raw?.nextPageToken ?? '';
        if (!pageToken) {
          break;
        }
      }
      return all;
    },

    async createCalendar(input: {
      displayName: string;
      description?: string;
      color?: string;
      timeZone?: string;
      requestId?: string;
    }): Promise<CalendarInfo> {
      const params = new URLSearchParams();
      if (input.requestId) {
        params.set('requestId', input.requestId);
      }
      const query = params.toString();
      const raw = await client.fetchJson<RawCalendar>(
        query ? `v1/calendars?${query}` : 'v1/calendars',
        jsonRequest('POST', {
          displayName: input.displayName,
          description: input.description ?? '',
          color: input.color ?? '#2563eb',
          timeZone: input.timeZone ?? 'UTC',
          visible: true,
        }),
      );
      return normalizeCalendar(raw);
    },

    async subscribeCalendar(input: {
      subscriptionUri: string;
      displayName?: string;
      color?: string;
      timeZone?: string;
      requestId?: string;
    }): Promise<CalendarInfo> {
      const raw = await client.fetchJson<{ calendar?: RawCalendar }>(
        'v1/calendars:subscribeCalendar',
        jsonRequest('POST', {
          subscriptionUri: input.subscriptionUri,
          displayName: input.displayName ?? '',
          color: input.color ?? '#0f766e',
          timeZone: input.timeZone ?? 'UTC',
          requestId: input.requestId ?? generateUuidV4(),
        }),
      );
      return normalizeCalendar(raw?.calendar);
    },

    async updateCalendar(
      calendarName: string,
      patch: {
        displayName?: string;
        description?: string;
        color?: string;
        timeZone?: string;
        visible?: boolean;
      },
    ): Promise<CalendarInfo> {
      const id = extractResourceId(calendarName);
      const mask: string[] = [];
      const body: Record<string, unknown> = { name: calendarName };
      if (patch.displayName !== undefined) {
        mask.push('display_name');
        body.displayName = patch.displayName;
      }
      if (patch.description !== undefined) {
        mask.push('description');
        body.description = patch.description;
      }
      if (patch.color !== undefined) {
        mask.push('color');
        body.color = patch.color;
      }
      if (patch.timeZone !== undefined) {
        mask.push('time_zone');
        body.timeZone = patch.timeZone;
      }
      if (patch.visible !== undefined) {
        mask.push('visible');
        body.visible = patch.visible;
      }
      const params = new URLSearchParams();
      if (mask.length > 0) {
        params.set('updateMask', mask.join(','));
      }
      const raw = await client.fetchJson<RawCalendar>(
        `v1/calendars/${encodeURIComponent(id)}?${params.toString()}`,
        jsonRequest('PATCH', body),
      );
      return normalizeCalendar(raw);
    },

    async deleteCalendar(calendarName: string, force = true): Promise<void> {
      const id = extractResourceId(calendarName);
      const query = force ? '?force=true' : '';
      await client.fetchJson<Record<string, never>>(
        `v1/calendars/${encodeURIComponent(id)}${query}`,
        { method: 'DELETE' },
      );
    },

    async refreshCalendar(calendarName: string): Promise<{
      calendar: CalendarInfo;
      upsertedEventCount: number;
      removedEventCount: number;
    }> {
      const id = extractResourceId(calendarName);
      const raw = await client.fetchJson<{
        calendar?: RawCalendar;
        upsertedEventCount?: number;
        removedEventCount?: number;
      }>(`v1/calendars/${encodeURIComponent(id)}:refresh`, jsonRequest('POST', {}));
      return {
        calendar: normalizeCalendar(raw?.calendar),
        upsertedEventCount: Number(raw?.upsertedEventCount ?? 0),
        removedEventCount: Number(raw?.removedEventCount ?? 0),
      };
    },

    async importIcs(
      calendarName: string,
      icsContent: string,
      replaceExisting: boolean,
    ): Promise<{
      calendar: CalendarInfo;
      importedEventCount: number;
      updatedEventCount: number;
      removedEventCount: number;
    }> {
      const id = extractResourceId(calendarName);
      const raw = await client.fetchJson<{
        calendar?: RawCalendar;
        importedEventCount?: number;
        updatedEventCount?: number;
        removedEventCount?: number;
      }>(
        `v1/calendars/${encodeURIComponent(id)}:importIcs`,
        jsonRequest('POST', { icsContent, replaceExisting }),
      );
      return {
        calendar: normalizeCalendar(raw?.calendar),
        importedEventCount: Number(raw?.importedEventCount ?? 0),
        updatedEventCount: Number(raw?.updatedEventCount ?? 0),
        removedEventCount: Number(raw?.removedEventCount ?? 0),
      };
    },

    async exportIcs(calendarName: string): Promise<{
      icsContent: string;
      suggestedFilename: string;
    }> {
      const id = extractResourceId(calendarName);
      const raw = await client.fetchJson<{
        icsContent?: string;
        suggestedFilename?: string;
      }>(`v1/calendars/${encodeURIComponent(id)}:exportIcs`);
      return {
        icsContent: raw?.icsContent ?? '',
        suggestedFilename: raw?.suggestedFilename || 'calendar.ics',
      };
    },

    async getEvent(eventName: string, signal?: AbortSignal): Promise<CalendarEventDetail> {
      const parts = eventName.split('/').filter(Boolean);
      const calendarId = parts[1] ?? '';
      const eventId = parts[3] ?? '';
      const raw = await client.fetchJson<RawCalendarEvent>(
        `v1/calendars/${encodeURIComponent(calendarId)}/events/${encodeURIComponent(eventId)}`,
        { signal },
      );
      return normalizeCalendarEvent(raw);
    },

    async createEvent(
      calendarName: string,
      input: CalendarEventWriteInput,
      requestId?: string,
    ): Promise<CalendarEventDetail> {
      const calendarId = extractResourceId(calendarName);
      const params = new URLSearchParams();
      if (requestId) {
        params.set('requestId', requestId);
      }
      const query = params.toString();
      const raw = await client.fetchJson<RawCalendarEvent>(
        `v1/calendars/${encodeURIComponent(calendarId)}/events${query ? `?${query}` : ''}`,
        jsonRequest('POST', buildEventPayload(input)),
      );
      return normalizeCalendarEvent(raw);
    },

    async updateEvent(
      eventName: string,
      input: CalendarEventWriteInput,
    ): Promise<CalendarEventDetail> {
      const parts = eventName.split('/').filter(Boolean);
      const calendarId = parts[1] ?? '';
      const eventId = parts[3] ?? '';
      const mask = [
        'summary',
        'description',
        'location',
        'uri',
        'all_day',
        input.allDay ? 'start_date' : 'start_time',
        input.allDay ? 'end_date' : 'end_time',
        'time_zone',
        'recurrence_rule',
        'confirmation',
        'categories',
        'semantic_kind',
        'importance',
        'badge',
      ];
      const params = new URLSearchParams({ updateMask: mask.join(',') });
      const raw = await client.fetchJson<RawCalendarEvent>(
        `v1/calendars/${encodeURIComponent(calendarId)}/events/${encodeURIComponent(eventId)}?${params.toString()}`,
        jsonRequest('PATCH', buildEventPayload(input, eventName)),
      );
      return normalizeCalendarEvent(raw);
    },

    async deleteEvent(eventName: string): Promise<void> {
      const parts = eventName.split('/').filter(Boolean);
      const calendarId = parts[1] ?? '';
      const eventId = parts[3] ?? '';
      await client.fetchJson<Record<string, never>>(
        `v1/calendars/${encodeURIComponent(calendarId)}/events/${encodeURIComponent(eventId)}`,
        { method: 'DELETE' },
      );
    },

    async queryOccurrences(
      input: {
        rangeStartTime: string;
        rangeEndTime: string;
        viewerTimeZone: string;
        semanticKinds?: readonly EventSemanticKind[];
        minImportance?: EventImportance;
        query?: string;
      },
      signal?: AbortSignal,
    ): Promise<{ occurrences: CalendarOccurrenceItem[]; truncated: boolean }> {
      const body: Record<string, unknown> = {
        rangeStartTime: input.rangeStartTime,
        rangeEndTime: input.rangeEndTime,
        viewerTimeZone: input.viewerTimeZone,
      };
      if (input.semanticKinds && input.semanticKinds.length > 0) {
        body.semanticKinds = [...input.semanticKinds];
      }
      if (input.minImportance && input.minImportance !== 'EVENT_IMPORTANCE_UNSPECIFIED') {
        body.minImportance = input.minImportance;
      }
      if (input.query?.trim()) {
        body.query = input.query.trim();
      }
      const raw = await client.fetchJson<{
        occurrences?: RawCalendarOccurrence[];
        truncated?: boolean;
      }>('v1/occurrences:query', jsonRequest('POST', body, signal));
      return {
        occurrences: (raw?.occurrences ?? []).map(normalizeOccurrence),
        truncated: Boolean(raw?.truncated),
      };
    },

    async summarizeChronicle(
      input: {
        rangeStartTime: string;
        rangeEndTime: string;
        viewerTimeZone: string;
        semanticKinds?: readonly EventSemanticKind[];
        minImportance?: EventImportance;
        query?: string;
        highlightLimit?: number;
      },
      signal?: AbortSignal,
    ): Promise<ChronicleSummaryData> {
      const body: Record<string, unknown> = {
        rangeStartTime: input.rangeStartTime,
        rangeEndTime: input.rangeEndTime,
        viewerTimeZone: input.viewerTimeZone,
        highlightLimit: input.highlightLimit ?? 300,
      };
      if (input.semanticKinds && input.semanticKinds.length > 0) {
        body.semanticKinds = [...input.semanticKinds];
      }
      if (input.minImportance && input.minImportance !== 'EVENT_IMPORTANCE_UNSPECIFIED') {
        body.minImportance = input.minImportance;
      }
      if (input.query?.trim()) {
        body.query = input.query.trim();
      }
      const raw = await client.fetchJson<{
        dayBuckets?: RawChronicleDayBucket[];
        totals?: RawChronicleTotals;
        highlights?: RawCalendarOccurrence[];
        truncated?: boolean;
      }>('v1/chronicle:summarize', jsonRequest('POST', body, signal));

      const dayBuckets: ChronicleDayBucketItem[] = [];
      for (const bucket of raw?.dayBuckets ?? []) {
        const normalized = normalizeDayBucket(bucket);
        if (normalized) {
          dayBuckets.push(normalized);
        }
      }

      return {
        dayBuckets,
        totals: {
          totalCount: Number(raw?.totals?.totalCount ?? 0),
          scheduleCount: Number(raw?.totals?.scheduleCount ?? 0),
          recordCount: Number(raw?.totals?.recordCount ?? 0),
          milestoneCount: Number(raw?.totals?.milestoneCount ?? 0),
          lowImportanceCount: Number(raw?.totals?.lowImportanceCount ?? 0),
          normalImportanceCount: Number(raw?.totals?.normalImportanceCount ?? 0),
          highImportanceCount: Number(raw?.totals?.highImportanceCount ?? 0),
          landmarkImportanceCount: Number(raw?.totals?.landmarkImportanceCount ?? 0),
        },
        highlights: (raw?.highlights ?? []).map(normalizeOccurrence),
        truncated: Boolean(raw?.truncated),
      };
    },

    async listCalDavConnections(signal?: AbortSignal): Promise<CalDavConnectionInfo[]> {
      const all: CalDavConnectionInfo[] = [];
      let pageToken = '';
      for (let page = 0; page < 10; page += 1) {
        const params = new URLSearchParams({ pageSize: '50' });
        if (pageToken) {
          params.set('pageToken', pageToken);
        }
        const raw = await client.fetchJson<{
          calDavConnections?: RawCalDavConnection[];
          nextPageToken?: string;
        }>(`v1/calDavConnections?${params.toString()}`, { signal });
        for (const item of raw?.calDavConnections ?? []) {
          all.push(normalizeCalDavConnection(item));
        }
        pageToken = raw?.nextPageToken ?? '';
        if (!pageToken) {
          break;
        }
      }
      return all;
    },

    async connectCalDavAccount(input: {
      serverUri: string;
      authMode: CalDavAuthMode;
      username: string;
      secret: string;
      displayName: string;
    }): Promise<{ connection: CalDavConnectionInfo; calendars: CalendarInfo[] }> {
      const raw = await client.fetchJson<{
        connection?: RawCalDavConnection;
        calendars?: RawCalendar[];
      }>(
        'v1/calDavConnections:connectCalDavAccount',
        jsonRequest('POST', {
          serverUri: input.serverUri,
          authMode: input.authMode,
          username: input.username,
          secret: input.secret,
          displayName: input.displayName,
        }),
      );
      return {
        connection: normalizeCalDavConnection(raw?.connection),
        calendars: (raw?.calendars ?? []).map(normalizeCalendar),
      };
    },

    async syncCalDavConnection(
      connectionName: string,
      force = false,
    ): Promise<{
      connection: CalDavConnectionInfo;
      syncedCalendarCount: number;
      processedEventCount: number;
    }> {
      const id = extractResourceId(connectionName);
      const raw = await client.fetchJson<{
        connection?: RawCalDavConnection;
        syncedCalendarCount?: number;
        processedEventCount?: number;
      }>(`v1/calDavConnections/${encodeURIComponent(id)}:sync`, jsonRequest('POST', { force }));
      return {
        connection: normalizeCalDavConnection(raw?.connection),
        syncedCalendarCount: Number(raw?.syncedCalendarCount ?? 0),
        processedEventCount: Number(raw?.processedEventCount ?? 0),
      };
    },

    async disconnectCalDavConnection(
      connectionName: string,
      deleteCalendars: boolean,
    ): Promise<{ deletedCalendarCount: number; preservedCalendarCount: number }> {
      const id = extractResourceId(connectionName);
      const raw = await client.fetchJson<{
        deletedCalendarCount?: number;
        preservedCalendarCount?: number;
      }>(
        `v1/calDavConnections/${encodeURIComponent(id)}:disconnect`,
        jsonRequest('POST', { deleteCalendars }),
      );
      return {
        deletedCalendarCount: Number(raw?.deletedCalendarCount ?? 0),
        preservedCalendarCount: Number(raw?.preservedCalendarCount ?? 0),
      };
    },
  };
}

export type CalendarApi = ReturnType<typeof createCalendarApi>;
