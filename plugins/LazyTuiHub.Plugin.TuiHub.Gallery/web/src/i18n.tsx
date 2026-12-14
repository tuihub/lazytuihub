import { type ReactNode, useCallback } from 'react';
import { IntlProvider, useIntl } from 'react-intl';
import enUS from './locales/en-US.json';
import zhCN from './locales/zh-CN.json';

export type GalleryLocale = 'en-US' | 'zh-CN';
export type GalleryMessageId = keyof typeof enUS;
export type GalleryMessageValues = Record<
  string,
  string | number | boolean | Date | null | undefined
>;
export type GalleryTranslateFn = (id: GalleryMessageId, values?: GalleryMessageValues) => string;

const zhMessages: Record<GalleryMessageId, string> = zhCN;
const enMessages: Record<keyof typeof zhCN, string> = enUS;

const CATALOGS: Record<GalleryLocale, Record<GalleryMessageId, string>> = {
  'en-US': enMessages,
  'zh-CN': zhMessages,
};

export function resolveGalleryLocale(rawLocale: string | undefined): GalleryLocale {
  return rawLocale?.trim().toLowerCase().startsWith('zh') ? 'zh-CN' : 'en-US';
}

export function GalleryIntlProvider({
  locale,
  children,
}: {
  readonly locale: GalleryLocale;
  readonly children: ReactNode;
}) {
  return (
    <IntlProvider locale={locale} defaultLocale="en-US" messages={CATALOGS[locale]}>
      {children}
    </IntlProvider>
  );
}

export function useGalleryI18n(): { locale: GalleryLocale; t: GalleryTranslateFn } {
  const intl = useIntl();
  const locale: GalleryLocale = intl.locale === 'zh-CN' ? 'zh-CN' : 'en-US';
  const t: GalleryTranslateFn = useCallback(
    (id, values) => intl.formatMessage({ id, defaultMessage: enMessages[id] }, values),
    [intl],
  );
  return { locale, t };
}

export function formatGalleryError(error: unknown, t: GalleryTranslateFn): string {
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message.trim();
  }
  return t('gallery.common.requestFailed');
}
