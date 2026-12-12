import type { GameAvailability, GameDetail, GameMetadata, GameShelfItem } from './types';

const PROVIDER_LABELS: Record<string, string> = {
  steam: 'Steam',
  bangumi: 'Bangumi',
  vndb: 'VNDB',
  discover: 'Auto-discover',
  folder: 'Folder',
};

const SCANNER_LABELS: Record<string, { label: string; description: string }> = {
  discover: {
    label: 'Auto-discover (recursive)',
    description: 'Recursively scans folders and detects game engines, manifests, and executables.',
  },
  folder: {
    label: 'Organized folder',
    description: 'Treats each top-level subfolder inside the directory as an installed game.',
  },
  steam: {
    label: 'Steam library',
    description: 'Reads Steam library folders and appmanifest_*.acf installation manifests.',
  },
};

export function formatProviderName(id: string): string {
  const mapped = PROVIDER_LABELS[id.toLowerCase()];
  if (mapped) return mapped;
  if (!id) return '';
  return id.charAt(0).toUpperCase() + id.slice(1);
}

export function formatScannerLabel(id: string): string {
  return SCANNER_LABELS[id.toLowerCase()]?.label ?? formatProviderName(id);
}

export function formatScannerDescription(id: string): string {
  return SCANNER_LABELS[id.toLowerCase()]?.description ?? `Scan installations using ${id}.`;
}

export function formatPlaytime(minutes: number | null | undefined): string {
  if (minutes === null || minutes === undefined || Number.isNaN(minutes) || minutes <= 0) {
    return '—';
  }
  if (minutes < 60) {
    return `${Math.round(minutes)}m`;
  }
  const hours = minutes / 60;
  if (hours >= 100) {
    return `${Math.round(hours)}h`;
  }
  return `${hours.toFixed(1)}h`;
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

export function formatSyncTime(iso: string | null | undefined, locale?: string): string {
  if (!iso) return 'Never synced';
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

export function formatSessionDuration(duration: string): string {
  const match = /^(?:(\d+)\.)?(\d{1,2}):(\d{2}):(\d{2})/.exec(duration);
  if (!match) return duration;
  const days = Number(match[1] ?? 0);
  const hours = Number(match[2] ?? 0) + days * 24;
  const minutes = Number(match[3] ?? 0);
  const totalMinutes = hours * 60 + minutes;
  return totalMinutes > 0 ? formatPlaytime(totalMinutes) : '<1m';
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

export function getShelfSubtitle(item: GameShelfItem): string {
  const parts: string[] = [];
  if (item.totalMinutes && item.totalMinutes > 0) {
    parts.push(formatPlaytime(item.totalMinutes));
  }
  if (item.providers.length > 0) {
    parts.push(item.providers.map(formatProviderName).join(' · '));
  } else {
    parts.push(item.summary);
  }
  return parts.join(' · ');
}

export function getDetailPlaytimeSummary(detail: GameDetail): {
  totalMinutes: number | null;
  lastPlayed: string | null;
} {
  let totalMinutes = 0;
  let hasMinutes = false;
  let latestMs = -1;
  let lastPlayed: string | null = null;

  for (const item of detail.availability) {
    const activity = item.activity;
    if (!activity) continue;
    if (typeof activity.totalMinutes === 'number') {
      totalMinutes += activity.totalMinutes;
      hasMinutes = true;
    }
    if (activity.lastPlayed) {
      const ms = Date.parse(activity.lastPlayed);
      if (!Number.isNaN(ms) && ms > latestMs) {
        latestMs = ms;
        lastPlayed = activity.lastPlayed;
      }
    }
  }

  return {
    totalMinutes: hasMinutes ? totalMinutes : null,
    lastPlayed,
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
        candidate = source.imageUrl;
        break;
      case 'Released':
        candidate = source.releaseDate;
        break;
      case 'Other title':
        candidate =
          source.alternativeTitle ??
          (source.otherTitles && source.otherTitles.length > 0
            ? source.otherTitles.join(', ')
            : null);
        break;
      case 'Developers':
        candidate =
          source.developers && source.developers.length > 0 ? source.developers.join(', ') : null;
        break;
      case 'Publishers':
        candidate =
          source.publishers && source.publishers.length > 0 ? source.publishers.join(', ') : null;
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
