import { type ReactNode, useCallback } from 'react';
import { IntlProvider, useIntl } from 'react-intl';
import enUS from './locales/en-US.json';
import zhCN from './locales/zh-CN.json';

export type ReaderLocale = 'en-US' | 'zh-CN';
export type ReaderMessageId = keyof typeof enUS;
export type ReaderMessageValues = Record<
  string,
  string | number | boolean | Date | null | undefined
>;
export type ReaderTranslateFn = (id: ReaderMessageId, values?: ReaderMessageValues) => string;

const zhMessages: Record<ReaderMessageId, string> = zhCN;
const enMessages: Record<keyof typeof zhCN, string> = enUS;

const CATALOGS: Record<ReaderLocale, Record<ReaderMessageId, string>> = {
  'en-US': enMessages,
  'zh-CN': zhMessages,
};

const READER_ERROR_REASON_KEYS: Readonly<Record<string, ReaderMessageId>> = {
  FEED_EXISTS: 'reader.error.feedExists',
  FEED_NOT_FOUND: 'reader.error.feedNotFound',
  INVALID_FEED_URI: 'reader.error.invalidFeedUri',
  INVALID_FEED_ID: 'reader.error.invalidFeedId',
  INVALID_FEED_NAME: 'reader.error.invalidFeedName',
  MISSING_FEED: 'reader.error.missingFeed',
  INVALID_UPDATE_MASK: 'reader.error.invalidUpdateMask',
  INVALID_REQUEST_ID: 'reader.error.invalidRequestId',
  INVALID_FILTER: 'reader.error.invalidFilter',
  INVALID_ARTICLE_NAME: 'reader.error.invalidArticleName',
  SESSION_EXPIRED: 'reader.error.sessionExpired',
  SESSION_REQUIRED: 'reader.error.sessionRequired',
  ACCESS_DENIED: 'reader.error.accessDenied',
  RESOURCE_NOT_FOUND: 'reader.error.resourceNotFound',
  WORKFLOW_UNAVAILABLE: 'reader.error.workflowUnavailable',
  NO_AVAILABLE_INSTANCE: 'reader.error.noAvailableInstance',
  INSTANCE_UNAVAILABLE: 'reader.error.instanceUnavailable',
  PACKET_REJECTED: 'reader.error.packetRejected',
  OUTCOME_UNKNOWN: 'reader.error.outcomeUnknown',
  PIPELINE_FAILED: 'reader.error.pipelineFailed',
  INVALID_PAGE_SIZE: 'reader.error.invalidPageSize',
  INVALID_PAGE_TOKEN: 'reader.error.invalidPageToken',
};

export function resolveReaderLocale(rawLocale: string | undefined): ReaderLocale {
  return rawLocale?.trim().toLowerCase().startsWith('zh') ? 'zh-CN' : 'en-US';
}

export function ReaderIntlProvider({
  locale,
  children,
}: {
  locale: ReaderLocale;
  children: ReactNode;
}) {
  return (
    <IntlProvider locale={locale} defaultLocale="en-US" messages={CATALOGS[locale]}>
      {children}
    </IntlProvider>
  );
}

export function useReaderI18n(): { locale: ReaderLocale; t: ReaderTranslateFn } {
  const intl = useIntl();
  const locale: ReaderLocale = intl.locale === 'zh-CN' ? 'zh-CN' : 'en-US';
  const t: ReaderTranslateFn = useCallback(
    (id, values) => intl.formatMessage({ id, defaultMessage: enMessages[id] }, values),
    [intl],
  );
  return { locale, t };
}

export function formatReaderError(error: unknown, t: ReaderTranslateFn, fallback?: string): string {
  const resolvedFallback = fallback ?? t('reader.common.requestFailed');
  if (error && typeof error === 'object') {
    const candidate = error as {
      reason?: unknown;
      status?: unknown;
      hasServerMessage?: unknown;
      message?: unknown;
    };
    if (typeof candidate.reason === 'string' && candidate.reason.trim().length > 0) {
      const key = READER_ERROR_REASON_KEYS[candidate.reason.trim()];
      if (key) {
        return t(key);
      }
    }
    if (candidate.hasServerMessage === false) {
      if (candidate.status === 401) {
        return t('reader.error.sessionRequired');
      }
      if (candidate.status === 403) {
        return t('reader.error.accessDenied');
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
