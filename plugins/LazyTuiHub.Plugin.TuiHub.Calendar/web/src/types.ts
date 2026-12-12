export type CalendarSourceKind =
  | 'CALENDAR_SOURCE_KIND_UNSPECIFIED'
  | 'LOCAL'
  | 'SUBSCRIPTION'
  | 'PLUGIN'
  | 'CALDAV';

export type CalDavAuthMode = 'CAL_DAV_AUTH_MODE_BASIC' | 'CAL_DAV_AUTH_MODE_BEARER';

export type EventConfirmation = 'CONFIRMED' | 'TENTATIVE' | 'CANCELLED';

export interface CivilDate {
  readonly year: number;
  readonly month: number;
  readonly day: number;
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
  readonly approximate: boolean;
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
  readonly approximate: boolean;
  readonly startTime: string;
  readonly endTime: string;
  readonly startDate: CivilDate;
  readonly endDate: CivilDate;
  readonly confirmation: EventConfirmation;
  readonly categories: readonly string[];
  readonly priority: number;
  readonly readOnly: boolean;
  readonly recurring: boolean;
}

export type CalendarViewMode = 'day' | 'week' | 'month' | 'year';

export type CalendarLayoutMode = 'wide' | 'medium' | 'mobile';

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
  readonly approximate: boolean;
  readonly startTime?: string;
  readonly endTime?: string;
  readonly startDate?: CivilDate;
  readonly endDate?: CivilDate;
  readonly timeZone: string;
  readonly recurrenceRule: string;
  readonly confirmation: EventConfirmation;
  readonly categories: readonly string[];
  readonly priority: number;
}
