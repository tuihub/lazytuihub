import type { GamesTranslateFn } from './i18n';
import type {
  GameAvailability,
  GameDetail,
  GameMetadata,
  GameShelfItem,
  ScannerInfo,
} from './types';

export const DEFAULT_EDITABLE_FIELDS = [
  'Released',
  'Developers',
  'Publishers',
  'Other title',
  'Cover',
  'Description',
] as const;

export function formatGameFieldLabel(field: string, t: GamesTranslateFn): string {
  switch (field) {
    case 'Released':
      return t('games.field.released');
    case 'Developers':
      return t('games.field.developers');
    case 'Publishers':
      return t('games.field.publishers');
    case 'Other title':
      return t('games.field.otherTitle');
    case 'Cover':
      return t('games.field.cover');
    case 'Description':
      return t('games.field.description');
    default:
      return field;
  }
}

export function formatProviderName(id: string, t: GamesTranslateFn): string {
  switch (id.toLowerCase()) {
    case 'steam':
      return 'Steam';
    case 'gog':
      return 'GOG';
    case 'bangumi':
      return 'Bangumi';
    case 'vndb':
      return 'VNDB';
    case 'discover':
      return t('games.provider.discover');
    case 'folder':
      return t('games.provider.folder');
    default:
      if (!id) return '';
      return id.charAt(0).toUpperCase() + id.slice(1);
  }
}

export function formatScannerName(scanner: ScannerInfo, t: GamesTranslateFn): string {
  switch (scanner.id.toLowerCase()) {
    case 'discover':
      return t('games.scanner.discover.name');
    case 'folder':
      return t('games.scanner.folder.name');
    case 'steam':
      return t('games.scanner.steam.name');
    default:
      return scanner.displayName || formatProviderName(scanner.id, t);
  }
}

export function formatScannerDescription(scanner: ScannerInfo, t: GamesTranslateFn): string {
  switch (scanner.id.toLowerCase()) {
    case 'discover':
      return t('games.scanner.discover.desc');
    case 'folder':
      return t('games.scanner.folder.desc');
    case 'steam':
      return t('games.scanner.steam.desc');
    default:
      return scanner.description;
  }
}

export function formatCredentialLabel(rawLabel: string, t: GamesTranslateFn): string {
  switch (rawLabel.trim().toLowerCase()) {
    case 'steam web api key':
      return t('games.credential.steamWebApiKey');
    case 'personal access token':
    case '':
      return t('games.credential.personalAccessToken');
    default:
      return rawLabel;
  }
}

export function formatAvailabilityStatus(status: string, t: GamesTranslateFn): string {
  switch (status.trim().toLowerCase()) {
    case 'installed':
      return t('games.status.installed');
    case 'owned':
      return t('games.status.owned');
    case 'online':
      return t('games.status.online');
    case 'playing':
      return t('games.status.playing');
    case 'completed':
    case 'played':
      return t('games.status.completed');
    case 'wishlist':
    case 'wish':
      return t('games.status.wishlist');
    case 'on hold':
    case 'on_hold':
      return t('games.status.onHold');
    case 'dropped':
      return t('games.status.dropped');
    default:
      return status;
  }
}

export function formatShelfSummary(item: GameShelfItem, t: GamesTranslateFn): string {
  if (item.accountCount > 0 && item.installationCount > 0) {
    return t('games.summary.onlineAndInstalled');
  }
  if (item.accountCount > 0) {
    return t('games.summary.online');
  }
  if (item.installationCount > 0) {
    return t('games.summary.installed');
  }
  return t('games.summary.personal');
}

export function formatPlaytime(minutes: number | null | undefined, t: GamesTranslateFn): string {
  if (minutes === null || minutes === undefined || Number.isNaN(minutes) || minutes <= 0) {
    return '—';
  }
  if (minutes < 60) {
    return t('games.duration.minutes', { count: Math.round(minutes) });
  }
  const hours = minutes / 60;
  if (hours >= 100) {
    return t('games.duration.hours', { value: Math.round(hours) });
  }
  return t('games.duration.hours', { value: hours.toFixed(1) });
}

export function formatDateTime(iso: string | null | undefined, locale?: string): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  try {
    return new Intl.DateTimeFormat(locale || undefined, {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    }).format(date);
  } catch {
    return date.toISOString().slice(0, 10);
  }
}

export function formatSyncTime(
  iso: string | null | undefined,
  locale: string,
  t: GamesTranslateFn,
): string {
  if (!iso) return t('games.time.neverSynced');
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  try {
    return new Intl.DateTimeFormat(locale || undefined, {
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    }).format(date);
  } catch {
    return date.toLocaleString();
  }
}

export function formatSessionDuration(duration: string, t: GamesTranslateFn): string {
  const trimmed = duration.trim();
  if (!trimmed) return '—';
  const protoMatch = /^(-?\d+(?:\.\d+)?)s$/.exec(trimmed);
  if (protoMatch) {
    const seconds = Number(protoMatch[1]);
    if (!Number.isFinite(seconds) || seconds <= 0) return t('games.duration.lessThanMinute');
    const totalMinutes = Math.round(seconds / 60);
    return totalMinutes > 0 ? formatPlaytime(totalMinutes, t) : t('games.duration.lessThanMinute');
  }
  const match = /^(?:(\d+)\.)?(\d{1,2}):(\d{2}):(\d{2})/.exec(trimmed);
  if (!match) return duration;
  const days = Number(match[1] ?? 0);
  const hours = Number(match[2] ?? 0) + days * 24;
  const minutes = Number(match[3] ?? 0);
  const totalMinutes = hours * 60 + minutes;
  return totalMinutes > 0 ? formatPlaytime(totalMinutes, t) : t('games.duration.lessThanMinute');
}

export function extractOriginRootPath(externalId: string): string {
  const slashIndex = externalId.indexOf('/');
  return slashIndex >= 0 ? externalId.slice(slashIndex + 1) : externalId;
}

export function extractObservationEvidence(obs: GameAvailability): string {
  return obs.location ?? obs.sourceId;
}

export function suggestSplitTitle(obs: GameAvailability, fallbackTitle: string): string {
  if (obs.location) {
    const trimmed = obs.location.replace(/[\\/]+$/, '');
    const parts = trimmed.split(/[\\/]/);
    const leaf = parts[parts.length - 1];
    if (leaf && leaf.trim().length > 0) {
      return leaf.trim();
    }
  }
  return fallbackTitle;
}

export function getShelfSubtitle(item: GameShelfItem, t: GamesTranslateFn): string {
  const parts: string[] = [];
  if (item.totalMinutes && item.totalMinutes > 0) {
    parts.push(formatPlaytime(item.totalMinutes, t));
  }
  if (item.providers.length > 0) {
    parts.push(item.providers.map((provider) => formatProviderName(provider, t)).join(' · '));
  } else {
    parts.push(formatShelfSummary(item, t));
  }
  return parts.join(' · ');
}

export function getDetailPlaytimeSummary(detail: GameDetail): {
  totalMinutes: number | null;
  lastPlayTime: string | null;
} {
  let totalMinutes = 0;
  let hasMinutes = false;
  let latestMs = -1;
  let lastPlayTime: string | null = null;

  for (const item of detail.availability) {
    const activity = item.activity;
    if (!activity) continue;
    if (typeof activity.totalMinutes === 'number') {
      totalMinutes += activity.totalMinutes;
      hasMinutes = true;
    }
    if (activity.lastPlayTime) {
      const ms = Date.parse(activity.lastPlayTime);
      if (!Number.isNaN(ms) && ms > latestMs) {
        latestMs = ms;
        lastPlayTime = activity.lastPlayTime;
      }
    }
  }

  return {
    totalMinutes: hasMinutes ? totalMinutes : null,
    lastPlayTime,
  };
}

export function getUpstreamField(
  sources: readonly GameMetadata[],
  fieldName: string,
): { value: string; source: string } | null {
  for (const source of sources) {
    let candidate: string | null | undefined;
    switch (fieldName) {
      case 'Description':
        candidate = source.description;
        break;
      case 'Cover':
        candidate = source.imageUri;
        break;
      case 'Released':
        candidate = source.released;
        break;
      case 'Other title':
        candidate =
          source.alternativeTitle ??
          (source.otherTitles.length > 0 ? source.otherTitles.join(', ') : null);
        break;
      case 'Developers':
        candidate = source.developers.length > 0 ? source.developers.join(', ') : null;
        break;
      case 'Publishers':
        candidate = source.publishers.length > 0 ? source.publishers.join(', ') : null;
        break;
      default:
        candidate = null;
    }
    if (candidate && candidate.trim().length > 0) {
      return {
        value: candidate,
        source: `${source.provider}:${source.externalId}`,
      };
    }
  }
  return null;
}

export function getSafeExternalUrl(url: string | null | undefined): string | null {
  if (!url) return null;
  try {
    const parsed = new URL(url);
    if (parsed.protocol === 'https:' || parsed.protocol === 'http:') {
      return parsed.href;
    }
  } catch {
    return null;
  }
  return null;
}

export function getInitials(title: string): string {
  const words = title.trim().split(/\s+/).filter(Boolean);
  if (words.length === 0) return '?';
  if (words.length === 1) return words[0].slice(0, 2).toUpperCase();
  return `${words[0][0] ?? ''}${words[1][0] ?? ''}`.toUpperCase();
}
