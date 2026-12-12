export type CalendarSourceKind =
  | 'CALENDAR_SOURCE_KIND_UNSPECIFIED'
  | 'LOCAL'
  | 'SUBSCRIPTION'
  | 'PLUGIN'
  | 'CALDAV';

export type CalDavAuthMode = 'CAL_DAV_AUTH_MODE_BASIC' | 'CAL_DAV_AUTH_MODE_BEARER';

export type EventConfirmation = 'CONFIRMED' | 'TENTATIVE' | 'CANCELLED';

export type EventSemanticKind = 'SCHEDULE' | 'RECORD' | 'MILESTONE';

export type EventImportance =
  | 'EVENT_IMPORTANCE_UNSPECIFIED'
  | 'LOW'
  | 'NORMAL'
  | 'HIGH'
  | 'LANDMARK';

export interface CivilDate {
  readonly year: number;
  readonly month: number;
  readonly day: number;
}

export interface EventTargetReference {
  readonly dataType: string;
  readonly key: string;
  readonly routeUri: string;
}

export interface CalendarInfo {
  readonly name: string;
  readonly id: string;
  readonly sourceKind: CalendarSourceKind;
  readonly displayName: string;
  readonly localizedTitles: Readonly<Record<string, string>>;
  readonly description: string;
  readonly color: string;
  readonly timeZone: string;
  readonly visible: boolean;
  readonly subscriptionUri: string;
  readonly ownerPluginId: string;
  readonly externalCalendarKey: string;
  readonly lastSyncTime: string | null;
  readonly lastSyncError: string;
  readonly eventCount: number;
  readonly canEditEvents: boolean;
  readonly canManage: boolean;
  readonly caldavConnection: string;
  readonly remoteUri: string;
}

export interface CalDavConnectionInfo {
  readonly name: string;
  readonly id: string;
  readonly displayName: string;
  readonly serverUri: string;
  readonly calendarHomeUri: string;
  readonly authMode: CalDavAuthMode;
  readonly username: string;
  readonly lastSyncTime: string | null;
  readonly lastSyncError: string;
  readonly calendarCount: number;
  readonly canManage: boolean;
}

export interface CalendarEventDetail {
  readonly name: string;
  readonly calendarName: string;
  readonly id: string;
  readonly icalUid: string;
  readonly recurrenceId: string;
  readonly summary: string;
  readonly description: string;
  readonly location: string;
  readonly uri: string;
  readonly allDay: boolean;
  readonly startTime: string | null;
  readonly endTime: string | null;
  readonly startDate: CivilDate | null;
  readonly endDate: CivilDate | null;
  readonly timeZone: string;
  readonly recurrenceRule: string;
  readonly exceptionTimes: readonly string[];
  readonly confirmation: EventConfirmation;
  readonly categories: readonly string[];
  readonly priority: number;
  readonly semanticKind: EventSemanticKind;
  readonly importance: EventImportance;
  readonly badge: string;
  readonly ownerPluginId: string;
  readonly targetReference: EventTargetReference | null;
  readonly attributes: Readonly<Record<string, string>>;
  readonly readOnly: boolean;
  readonly createTime: string | null;
  readonly updateTime: string | null;
}

export interface CalendarOccurrenceItem {
  readonly occurrenceKey: string;
  readonly calendarEvent: string;
  readonly calendar: string;
  readonly icalUid: string;
  readonly summary: string;
  readonly description: string;
  readonly location: string;
  readonly uri: string;
  readonly calendarColor: string;
  readonly allDay: boolean;
  readonly startTime: string;
  readonly endTime: string;
  readonly startDate: CivilDate;
  readonly endDate: CivilDate;
  readonly confirmation: EventConfirmation;
  readonly categories: readonly string[];
  readonly priority: number;
  readonly semanticKind: EventSemanticKind;
  readonly importance: EventImportance;
  readonly badge: string;
  readonly ownerPluginId: string;
  readonly targetReference: EventTargetReference | null;
  readonly attributes: Readonly<Record<string, string>>;
  readonly readOnly: boolean;
  readonly recurring: boolean;
}

export interface ChronicleDayBucketItem {
  readonly date: CivilDate;
  readonly dateKey: string;
  readonly scheduleCount: number;
  readonly recordCount: number;
  readonly milestoneCount: number;
  readonly totalCount: number;
  readonly highestImportance: EventImportance;
}

export interface ChronicleTotalsSummary {
  readonly totalCount: number;
  readonly scheduleCount: number;
  readonly recordCount: number;
  readonly milestoneCount: number;
  readonly lowImportanceCount: number;
  readonly normalImportanceCount: number;
  readonly highImportanceCount: number;
  readonly landmarkImportanceCount: number;
}

export interface ChronicleSummaryData {
  readonly dayBuckets: readonly ChronicleDayBucketItem[];
  readonly totals: ChronicleTotalsSummary;
  readonly highlights: readonly CalendarOccurrenceItem[];
  readonly truncated: boolean;
}

export type CalendarViewMode = 'day' | 'week' | 'month' | 'year';

export type SemanticFilterMode = 'all' | 'schedules' | 'chronicle';

export type ImportanceFilterMode = 'all' | 'NORMAL' | 'HIGH' | 'LANDMARK';

export type ActiveCalendarDialog =
  | { readonly type: 'create-calendar' }
  | { readonly type: 'edit-calendar'; readonly calendar: CalendarInfo }
  | { readonly type: 'delete-calendar'; readonly calendar: CalendarInfo }
  | { readonly type: 'subscribe-calendar' }
  | { readonly type: 'connect-caldav' }
  | { readonly type: 'disconnect-caldav'; readonly connection: CalDavConnectionInfo }
  | { readonly type: 'import-ics'; readonly calendar: CalendarInfo }
  | {
      readonly type: 'create-event';
      readonly initialDateKey?: string;
      readonly initialHour?: number;
      readonly defaultCalendarName?: string;
    }
  | { readonly type: 'edit-event'; readonly eventName: string };

export interface CalendarEventWriteInput {
  readonly summary: string;
  readonly description: string;
  readonly location: string;
  readonly uri: string;
  readonly allDay: boolean;
  readonly startTime?: string;
  readonly endTime?: string;
  readonly startDate?: CivilDate;
  readonly endDate?: CivilDate;
  readonly timeZone: string;
  readonly recurrenceRule: string;
  readonly confirmation: EventConfirmation;
  readonly categories: readonly string[];
  readonly semanticKind: EventSemanticKind;
  readonly importance: EventImportance;
  readonly badge: string;
}
