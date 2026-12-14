import type { AudioScope } from './types';

const VALID_SCOPES: ReadonlySet<AudioScope> = new Set([
  'all',
  'continue',
  'local',
  'online',
  'needs-match',
  'favorites',
  'origins',
]);

export interface ParsedAudioRoute {
  readonly scope: AudioScope;
  readonly workId: string | null;
}

export function parseAudioRoute(path: string, searchParams: URLSearchParams): ParsedAudioRoute {
  const segment = path.replace(/^\/+|\/+$/g, '').split('/')[0] ?? '';
  const scope: AudioScope = VALID_SCOPES.has(segment as AudioScope)
    ? (segment as AudioScope)
    : 'all';
  const work = searchParams.get('work');
  return {
    scope,
    workId: work && work.trim().length > 0 ? work.trim() : null,
  };
}

export function buildAudioHref(scope: AudioScope, workId: string | null): string {
  const params = new URLSearchParams();
  if (workId && scope !== 'origins') {
    params.set('work', workId);
  }
  const query = params.toString();
  return query ? `${scope}?${query}` : scope;
}
