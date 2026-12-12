import type { ReaderTranslateFn } from './i18n';

export function formatRelativeTime(
  isoTimestamp: string | undefined,
  locale: string,
  justNowLabel: string,
): string {
  if (!isoTimestamp) {
    return '';
  }
  const date = new Date(isoTimestamp);
  if (Number.isNaN(date.getTime())) {
    return '';
  }

  const diffSeconds = Math.round((date.getTime() - Date.now()) / 1000);
  const absSeconds = Math.abs(diffSeconds);

  if (absSeconds < 45) {
    return justNowLabel;
  }

  try {
    const rtf = new Intl.RelativeTimeFormat(locale || undefined, {
      numeric: 'auto',
      style: 'short',
    });
    if (absSeconds < 3600) {
      return rtf.format(Math.round(diffSeconds / 60), 'minute');
    }
    if (absSeconds < 86400) {
      return rtf.format(Math.round(diffSeconds / 3600), 'hour');
    }
    if (absSeconds < 86400 * 7) {
      return rtf.format(Math.round(diffSeconds / 86400), 'day');
    }
  } catch {
    // Fall back to date formatting if locale is unsupported.
  }

  const now = new Date();
  const sameYear = date.getFullYear() === now.getFullYear();
  try {
    return new Intl.DateTimeFormat(locale || undefined, {
      month: 'short',
      day: 'numeric',
      ...(sameYear ? {} : { year: 'numeric' }),
    }).format(date);
  } catch {
    return date.toLocaleDateString();
  }
}

export function formatFullDateTime(
  isoTimestamp: string | undefined,
  locale: string,
  undatedLabel: string,
): string {
  if (!isoTimestamp) {
    return undatedLabel;
  }
  const date = new Date(isoTimestamp);
  if (Number.isNaN(date.getTime())) {
    return undatedLabel;
  }
  try {
    return new Intl.DateTimeFormat(locale || undefined, {
      dateStyle: 'medium',
      timeStyle: 'short',
    }).format(date);
  } catch {
    return date.toLocaleString();
  }
}

export function extractHost(url: string | undefined): string {
  if (!url) {
    return '';
  }
  try {
    return new URL(url).host;
  } catch {
    return '';
  }
}

export function formatSourceFallbackLabel(
  source: string,
  t: ReaderTranslateFn,
  uri?: string,
): string {
  const host = extractHost(uri);
  if (host) {
    return host;
  }
  if (!source) {
    return t('reader.source.unknown');
  }
  if (source.startsWith('feeds/')) {
    return t('reader.source.archived', { id: source.slice(6, 14) });
  }
  return source;
}
