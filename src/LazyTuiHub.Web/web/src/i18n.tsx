import { type ReactNode, useCallback } from 'react';
import { FormattedMessage, IntlProvider, useIntl } from 'react-intl';
import enUS from './locales/en-US.json';
import zhCN from './locales/zh-CN.json';
import type { SupportedLocale } from './state/shellStore';

export type HostMessageId = keyof typeof enUS;
export type HostMessageValues = Record<string, string | number | boolean | Date | null | undefined>;
export type HostRichValues = Record<
  string,
  | string
  | number
  | boolean
  | Date
  | ReactNode
  | ((chunks: ReactNode[]) => ReactNode)
  | null
  | undefined
>;
export type HostTranslateFn = (id: HostMessageId, values?: HostMessageValues) => string;

const zhMessages: Record<HostMessageId, string> = zhCN;
const enMessages: Record<keyof typeof zhCN, string> = enUS;

const CATALOGS: Record<SupportedLocale, Record<HostMessageId, string>> = {
  'en-US': enMessages,
  'zh-CN': zhMessages,
};

export function HostIntlProvider({
  locale,
  children,
}: {
  locale: SupportedLocale;
  children: ReactNode;
}) {
  return (
    <IntlProvider locale={locale} defaultLocale="en-US" messages={CATALOGS[locale]}>
      {children}
    </IntlProvider>
  );
}

export function useHostI18n(): { locale: SupportedLocale; t: HostTranslateFn } {
  const intl = useIntl();
  const locale: SupportedLocale = intl.locale === 'zh-CN' ? 'zh-CN' : 'en-US';
  const t: HostTranslateFn = useCallback(
    (id, values) => intl.formatMessage({ id, defaultMessage: enMessages[id] }, values),
    [intl],
  );
  return { locale, t };
}

export function HostMessage({ id, values }: { id: HostMessageId; values?: HostRichValues }) {
  return <FormattedMessage id={id} defaultMessage={enMessages[id]} values={values} />;
}
