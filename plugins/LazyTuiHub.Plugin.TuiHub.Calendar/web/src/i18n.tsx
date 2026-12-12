import { type ReactNode, useCallback } from 'react';
import { IntlProvider, useIntl } from 'react-intl';
import enUS from './locales/en-US.json';
import zhCN from './locales/zh-CN.json';
import type { CalendarInfo } from './types';

export type CalendarLocale = 'en-US' | 'zh-CN';
export type CalendarMessageId = keyof typeof enUS;
export type CalendarMessageValues = Record<
  string,
  string | number | boolean | Date | null | undefined
>;
export type CalendarTranslateFn = (id: CalendarMessageId, values?: CalendarMessageValues) => string;

const zhMessages: Record<CalendarMessageId, string> = zhCN;
const enMessages: Record<keyof typeof zhCN, string> = enUS;

const CATALOGS: Record<CalendarLocale, Record<CalendarMessageId, string>> = {
  'en-US': enMessages,
  'zh-CN': zhMessages,
};

const CALENDAR_ERROR_REASON_KEYS: Readonly<Record<string, CalendarMessageId>> = {
  CALENDAR_NOT_FOUND: 'calendar.error.calendarNotFound',
  EVENT_NOT_FOUND: 'calendar.error.eventNotFound',
  CALENDAR_READ_ONLY: 'calendar.error.calendarReadOnly',
  CALENDAR_NOT_EMPTY: 'calendar.error.calendarNotEmpty',
  CALENDAR_NOT_REFRESHABLE: 'calendar.error.calendarNotRefreshable',
  INVALID_SUBSCRIPTION_URI: 'calendar.error.invalidSubscriptionUri',
  SUBSCRIPTION_EXISTS: 'calendar.error.subscriptionExists',
  INVALID_TIME_RANGE: 'calendar.error.invalidTimeRange',
  INVALID_RECURRENCE_RULE: 'calendar.error.invalidRecurrenceRule',
  INVALID_ICS_CONTENT: 'calendar.error.invalidIcsContent',
  ICS_PAYLOAD_TOO_LARGE: 'calendar.error.icsPayloadTooLarge',
  INVALID_TIME_ZONE: 'calendar.error.invalidTimeZone',
  INVALID_PRIORITY: 'calendar.error.invalidPriority',
  INVALID_DATE: 'calendar.error.invalidDate',
  MISSING_SUMMARY: 'calendar.error.missingSummary',
  MISSING_SECRET: 'calendar.error.missingSecret',
  INVALID_CALDAV_URI: 'calendar.error.invalidCalDavUri',
  CALDAV_AUTH_FAILED: 'calendar.error.calDavAuthFailed',
  CALDAV_DISCOVERY_FAILED: 'calendar.error.calDavDiscoveryFailed',
  CALDAV_SYNC_FAILED: 'calendar.error.calDavSyncFailed',
  CALDAV_WRITE_FAILED: 'calendar.error.calDavWriteFailed',
  CALDAV_CONFLICT: 'calendar.error.calDavConflict',
  CALDAV_DISCONNECTED: 'calendar.error.calDavDisconnected',
  CALDAV_SECRET_UNAVAILABLE: 'calendar.error.calDavSecretUnavailable',
  CALDAV_CONNECTION_NOT_FOUND: 'calendar.error.calDavConnectionNotFound',
  SESSION_EXPIRED: 'calendar.error.sessionExpired',
  SESSION_REQUIRED: 'calendar.error.sessionRequired',
  ACCESS_DENIED: 'calendar.error.accessDenied',
  RESOURCE_NOT_FOUND: 'calendar.error.resourceNotFound',
  WORKFLOW_UNAVAILABLE: 'calendar.error.workflowUnavailable',
  PIPELINE_FAILED: 'calendar.error.pipelineFailed',
};

export function resolveCalendarLocale(rawLocale: string | undefined): CalendarLocale {
  return rawLocale?.trim().toLowerCase().startsWith('zh') ? 'zh-CN' : 'en-US';
}

export function resolveCalendarDisplayName(
  calendar: Pick<CalendarInfo, 'displayName' | 'localizedTitles'>,
  locale: string,
): string {
  const exact = calendar.localizedTitles[locale]?.trim();
  if (exact) {
    return exact;
  }
  const targetLower = locale.toLowerCase();
  const targetLang = targetLower.split('-')[0];
  let prefixMatch: string | null = null;
  for (const [key, value] of Object.entries(calendar.localizedTitles)) {
    const trimmed = value.trim();
    if (!trimmed) {
      continue;
    }
    const keyLower = key.toLowerCase();
    if (keyLower === targetLower) {
      return trimmed;
    }
    if (!prefixMatch && keyLower.split('-')[0] === targetLang) {
      prefixMatch = trimmed;
    }
  }
  return prefixMatch ?? calendar.displayName;
}

export function CalendarIntlProvider({
  locale,
  children,
}: {
  readonly locale: CalendarLocale;
  readonly children: ReactNode;
}) {
  return (
    <IntlProvider locale={locale} defaultLocale="en-US" messages={CATALOGS[locale]}>
      {children}
    </IntlProvider>
  );
}

export function useCalendarI18n(): { locale: CalendarLocale; t: CalendarTranslateFn } {
  const intl = useIntl();
  const locale: CalendarLocale = intl.locale === 'zh-CN' ? 'zh-CN' : 'en-US';
  const t: CalendarTranslateFn = useCallback(
    (id, values) => intl.formatMessage({ id, defaultMessage: enMessages[id] }, values),
    [intl],
  );
  return { locale, t };
}

export function formatCalendarError(
  error: unknown,
  t: CalendarTranslateFn,
  fallback?: string,
): string {
  const resolvedFallback = fallback ?? t('calendar.common.requestFailed');
  if (error && typeof error === 'object') {
    const candidate = error as {
      reason?: unknown;
      status?: unknown;
      hasServerMessage?: unknown;
      message?: unknown;
    };
    if (typeof candidate.reason === 'string' && candidate.reason.trim().length > 0) {
      const key = CALENDAR_ERROR_REASON_KEYS[candidate.reason.trim()];
      if (key) {
        return t(key);
      }
    }
    if (candidate.hasServerMessage === false) {
      if (candidate.status === 401) {
        return t('calendar.error.sessionRequired');
      }
      if (candidate.status === 403) {
        return t('calendar.error.accessDenied');
      }
      return resolvedFallback;
    }
    if (typeof candidate.message === 'string' && candidate.message.trim().length > 0) {
      return candidate.message.trim();
    }
  }
  if (typeof error === 'string' && error.trim().length > 0) {
    return error.trim();
  }
  return resolvedFallback;
}
