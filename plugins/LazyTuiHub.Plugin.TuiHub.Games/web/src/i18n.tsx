import { type ReactNode, useCallback } from 'react';
import { IntlProvider, useIntl } from 'react-intl';
import enUS from './locales/en-US.json';
import zhCN from './locales/zh-CN.json';

export type GamesLocale = 'en-US' | 'zh-CN';
export type GamesMessageId = keyof typeof enUS;
export type GamesMessageValues = Record<
  string,
  string | number | boolean | Date | null | undefined
>;
export type GamesTranslateFn = (id: GamesMessageId, values?: GamesMessageValues) => string;

const zhMessages: Record<GamesMessageId, string> = zhCN;
const enMessages: Record<keyof typeof zhCN, string> = enUS;

const CATALOGS: Record<GamesLocale, Record<GamesMessageId, string>> = {
  'en-US': enMessages,
  'zh-CN': zhMessages,
};

const GAMES_ERROR_REASON_KEYS: Readonly<Record<string, GamesMessageId>> = {
  MISSING_TITLE: 'games.error.missingTitle',
  INVALID_CATALOG_QUERY: 'games.error.invalidCatalogQuery',
  INVALID_PAGE_SIZE: 'games.error.invalidPageSize',
  INVALID_PAGE_TOKEN: 'games.error.invalidPageToken',
  MISSING_PROVIDER: 'games.error.missingProvider',
  INVALID_SCAN_REQUEST: 'games.error.invalidScanRequest',
  EMPTY_METADATA_EDIT: 'games.error.emptyMetadataEdit',
  INVALID_CATALOG_REFERENCE: 'games.error.invalidCatalogReference',
  SESSION_EXPIRED: 'games.error.sessionExpired',
  SESSION_REQUIRED: 'games.error.sessionRequired',
  ACCESS_DENIED: 'games.error.accessDenied',
  RESOURCE_NOT_FOUND: 'games.error.resourceNotFound',
  WORKFLOW_UNAVAILABLE: 'games.error.workflowUnavailable',
  NO_AVAILABLE_INSTANCE: 'games.error.noAvailableInstance',
  INSTANCE_UNAVAILABLE: 'games.error.instanceUnavailable',
  PACKET_REJECTED: 'games.error.packetRejected',
  OUTCOME_UNKNOWN: 'games.error.outcomeUnknown',
  PIPELINE_FAILED: 'games.error.pipelineFailed',
};

export function resolveGamesLocale(rawLocale: string | undefined): GamesLocale {
  return rawLocale?.trim().toLowerCase().startsWith('zh') ? 'zh-CN' : 'en-US';
}

export function GamesIntlProvider({
  locale,
  children,
}: {
  locale: GamesLocale;
  children: ReactNode;
}) {
  return (
    <IntlProvider locale={locale} defaultLocale="en-US" messages={CATALOGS[locale]}>
      {children}
    </IntlProvider>
  );
}

export function useGamesI18n(): { locale: GamesLocale; t: GamesTranslateFn } {
  const intl = useIntl();
  const locale: GamesLocale = intl.locale === 'zh-CN' ? 'zh-CN' : 'en-US';
  const t: GamesTranslateFn = useCallback(
    (id, values) => intl.formatMessage({ id, defaultMessage: enMessages[id] }, values),
    [intl],
  );
  return { locale, t };
}

export function formatGamesError(error: unknown, t: GamesTranslateFn, fallback?: string): string {
  const resolvedFallback = fallback ?? t('games.common.requestFailed');
  if (error && typeof error === 'object') {
    const candidate = error as {
      reason?: unknown;
      status?: unknown;
      hasServerMessage?: unknown;
      message?: unknown;
    };
    if (typeof candidate.reason === 'string' && candidate.reason.trim().length > 0) {
      const key = GAMES_ERROR_REASON_KEYS[candidate.reason.trim()];
      if (key) {
        return t(key);
      }
    }
    if (candidate.hasServerMessage === false) {
      if (candidate.status === 401) {
        return t('games.error.sessionRequired');
      }
      if (candidate.status === 403) {
        return t('games.error.accessDenied');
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
