import type { HostTranslateFn } from '../i18n';
import { notifyHost } from '../state/shellStore';
import type { AccessGrantMode, AuthorizationFlowInfo, SessionSummary } from '../types/api';
import { formatHostError } from './apiClient';

const READ_BIT = 1;
const WRITE_BIT = 2;
const MANAGE_BIT = 4;
const ALL_BITS = READ_BIT | WRITE_BIT | MANAGE_BIT;

function parseModeBits(raw: string | undefined): number {
  switch ((raw ?? '').trim().toLowerCase()) {
    case 'read':
      return READ_BIT;
    case 'write':
      return WRITE_BIT;
    case 'read-write':
    case 'readwrite':
      return READ_BIT | WRITE_BIT;
    case 'manage':
      return MANAGE_BIT;
    case 'all':
      return ALL_BITS;
    case 'none':
      return 0;
    default: {
      let bits = 0;
      for (const part of (raw ?? '').trim().toLowerCase().split('-')) {
        if (part === 'read') bits |= READ_BIT;
        if (part === 'write') bits |= WRITE_BIT;
        if (part === 'manage') bits |= MANAGE_BIT;
      }
      return bits;
    }
  }
}

function coversUri(scope: string, target: string): boolean {
  return scope === target || target.startsWith(`${scope}/`);
}

export function sessionAllowsUri(
  session: SessionSummary | null,
  uri: string,
  mode: Exclude<AccessGrantMode, 'none'>,
): boolean {
  if (!session || !uri) {
    return false;
  }
  const required = parseModeBits(mode);
  if (required === 0) {
    return true;
  }
  const maxMode = parseModeBits(session.maxMode || 'all');
  let allowed = 0;
  let denied = 0;
  for (const grant of session.grants) {
    if (!grant.uri || !coversUri(grant.uri, uri)) {
      continue;
    }
    let bits = 0;
    if (grant.canRead) bits |= READ_BIT;
    if (grant.canWrite) bits |= WRITE_BIT;
    if (grant.canManage) bits |= MANAGE_BIT;
    if (grant.denied) {
      denied |= bits;
    } else {
      allowed |= bits;
    }
  }
  const effective = allowed & ~denied & maxMode;
  return (effective & required) === required;
}

export function notifyAuthorizationFlowOutcome(
  flow: AuthorizationFlowInfo,
  t: HostTranslateFn,
  onApproved?: () => void,
): void {
  if (flow.status === 'approved') {
    notifyHost({
      tone: 'positive',
      title: t('authorization.approvedTitle'),
      description: flow.resourceUri,
    });
    onApproved?.();
    return;
  }
  if (flow.status === 'pending') {
    notifyHost({
      tone: 'info',
      title: t('authorization.pendingTitle'),
      description: flow.resourceUri,
    });
    return;
  }
  notifyHost({
    tone: 'notice',
    title: t('authorization.deniedTitle'),
    description: flow.resolutionNote ?? flow.resourceUri,
  });
}

export function notifyAuthorizationFlowError(
  error: unknown,
  t: HostTranslateFn,
  locale: string,
): void {
  notifyHost({
    tone: 'negative',
    title: t('common.requestFailed'),
    description: formatHostError(error, t, t('common.requestFailed'), locale),
  });
}
