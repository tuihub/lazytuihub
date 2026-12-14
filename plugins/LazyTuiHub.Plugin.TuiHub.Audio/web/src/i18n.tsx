import { type ReactNode, useCallback } from 'react';
import { IntlProvider, useIntl } from 'react-intl';
import enUS from './locales/en-US.json';
import zhCN from './locales/zh-CN.json';

export type AudioLocale = 'en-US' | 'zh-CN';
export type AudioMessageId = keyof typeof enUS;
export type AudioMessageValues = Record<
  string,
  string | number | boolean | Date | null | undefined
>;
export type AudioTranslateFn = (id: AudioMessageId, values?: AudioMessageValues) => string;

const zhMessages: Record<AudioMessageId, string> = zhCN;
const enMessages: Record<keyof typeof zhCN, string> = enUS;

const CATALOGS: Record<AudioLocale, Record<AudioMessageId, string>> = {
  'en-US': enMessages,
  'zh-CN': zhMessages,
};

export function resolveAudioLocale(rawLocale: string | undefined): AudioLocale {
  return rawLocale?.trim().toLowerCase().startsWith('zh') ? 'zh-CN' : 'en-US';
}

export function AudioIntlProvider({
  locale,
  children,
}: {
  readonly locale: AudioLocale;
  readonly children: ReactNode;
}) {
  return (
    <IntlProvider locale={locale} defaultLocale="en-US" messages={CATALOGS[locale]}>
      {children}
    </IntlProvider>
  );
}

export function useAudioI18n(): { locale: AudioLocale; t: AudioTranslateFn } {
  const intl = useIntl();
  const locale: AudioLocale = intl.locale === 'zh-CN' ? 'zh-CN' : 'en-US';
  const t: AudioTranslateFn = useCallback(
    (id, values) => intl.formatMessage({ id, defaultMessage: enMessages[id] }, values),
    [intl],
  );
  return { locale, t };
}

export function formatAudioError(error: unknown, t: AudioTranslateFn): string {
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message.trim();
  }
  return t('audio.common.requestFailed');
}
