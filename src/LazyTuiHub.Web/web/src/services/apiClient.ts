import type { HostMessageId, HostTranslateFn } from '../i18n';
import { useShellStore } from '../state/shellStore';
import type { AuthenticateUserResponse } from '../types/api';

export interface ApiErrorDetails {
  readonly reason?: string | null;
  readonly domain?: string | null;
  readonly metadata?: Readonly<Record<string, string>>;
  readonly localizedMessages?: Readonly<Record<string, string>>;
  readonly hasServerMessage?: boolean;
}

export class ApiError extends Error {
  readonly status: number;
  readonly body: unknown;
  readonly reason: string | null;
  readonly domain: string | null;
  readonly metadata: Readonly<Record<string, string>>;
  readonly localizedMessages: Readonly<Record<string, string>>;
  readonly hasServerMessage: boolean;

  constructor(status: number, message: string, body?: unknown, details?: ApiErrorDetails) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.body = body;
    this.reason = details?.reason ?? null;
    this.domain = details?.domain ?? null;
    this.metadata = details?.metadata ?? {};
    this.localizedMessages = details?.localizedMessages ?? {};
    this.hasServerMessage = details?.hasServerMessage ?? false;
  }
}

const HOST_ERROR_REASON_KEYS: Readonly<Record<string, HostMessageId>> = {
  INVALID_CREDENTIALS: 'error.invalidCredentials',
  SESSION_EXPIRED: 'error.sessionExpired',
  SESSION_REQUIRED: 'error.sessionRequired',
  ACCESS_DENIED: 'error.accessDenied',
  RESOURCE_NOT_FOUND: 'error.resourceNotFound',
  WORKFLOW_UNAVAILABLE: 'error.workflowUnavailable',
  NO_AVAILABLE_INSTANCE: 'error.noAvailableInstance',
  INSTANCE_UNAVAILABLE: 'error.instanceUnavailable',
  PACKET_REJECTED: 'error.packetRejected',
  OUTCOME_UNKNOWN: 'error.outcomeUnknown',
  PIPELINE_FAILED: 'error.pipelineFailed',
  INVALID_WORKFLOW: 'error.invalidWorkflow',
  INVALID_BUFFER_CAPACITY: 'error.invalidBufferCapacity',
  INVALID_NODE_SETTINGS: 'error.invalidNodeSettings',
  INVALID_CAPABILITY: 'error.invalidCapability',
  INVALID_HOOK: 'error.invalidHook',
  INVALID_RETENTION_TARGET: 'error.invalidRetentionTarget',
  INVALID_PAGE_SIZE: 'error.invalidPageSize',
  INVALID_PAGE_TOKEN: 'error.invalidPageToken',
};

function matchLocalizedMessage(
  localizedMessages: Readonly<Record<string, string>>,
  locale: string | undefined,
): string | null {
  if (!locale) {
    return null;
  }
  const exact = localizedMessages[locale]?.trim();
  if (exact) {
    return exact;
  }
  const targetLower = locale.toLowerCase();
  const targetLang = targetLower.split('-')[0];
  let prefixMatch: string | null = null;
  for (const [key, value] of Object.entries(localizedMessages)) {
    const trimmed = value.trim();
    if (!trimmed) {
      continue;
    }
    const keyLower = key.toLowerCase();
    if (keyLower === targetLower) {
      return trimmed;
    }
    if (!prefixMatch && keyLower.split('-')[0] === targetLang) {
      prefixMatch = trimmed;
    }
  }
  return prefixMatch;
}

export function buildAuthHeaders(extra?: HeadersInit): Headers {
  const headers = new Headers(extra);
  const { authToken, selectedAccount } = useShellStore.getState();
  if (authToken && !headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${authToken}`);
  }
  if (selectedAccount && !headers.has('X-LazyTuiHub-Account')) {
    headers.set('X-LazyTuiHub-Account', selectedAccount);
  }
  return headers;
}

export function formatHostError(
  error: unknown,
  t: HostTranslateFn,
  fallback: string,
  locale?: string,
): string {
  if (error instanceof ApiError) {
    const serverLocalized = matchLocalizedMessage(error.localizedMessages, locale);
    if (serverLocalized) {
      return serverLocalized;
    }
    if (error.reason) {
      const key = HOST_ERROR_REASON_KEYS[error.reason];
      if (key) {
        return t(key);
      }
    }
    if (!error.reason && !error.hasServerMessage) {
      if (error.status === 401) {
        return t('error.sessionRequired');
      }
      if (error.status === 403) {
        return typeof window !== 'undefined' && window.location.protocol !== 'https:'
          ? t('error.httpsRequired')
          : t('error.accessDenied');
      }
      return fallback;
    }
    if (error.message.trim().length > 0) {
      return error.message;
    }
    return fallback;
  }
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message;
  }
  return fallback;
}

function parseRpcDetails(record: Record<string, unknown>): {
  reason: string | null;
  domain: string | null;
  metadata: Record<string, string>;
  localizedMessages: Record<string, string>;
} {
  let reason: string | null = null;
  let domain: string | null = null;
  const metadata: Record<string, string> = {};
  const localizedMessages: Record<string, string> = {};

  const nestedError =
    record.error && typeof record.error === 'object'
      ? (record.error as Record<string, unknown>)
      : null;
  const detailsList = Array.isArray(record.details)
    ? record.details
    : Array.isArray(nestedError?.details)
      ? nestedError.details
      : [];

  for (const entry of detailsList) {
    if (!entry || typeof entry !== 'object') {
      continue;
    }
    const item = entry as Record<string, unknown>;
    const typeUrl = typeof item['@type'] === 'string' ? item['@type'] : '';
    if (typeUrl === 'google.rpc.ErrorInfo' || typeUrl.endsWith('/google.rpc.ErrorInfo')) {
      if (typeof item.reason === 'string' && item.reason.trim().length > 0) {
        reason = item.reason.trim();
      }
      if (typeof item.domain === 'string' && item.domain.trim().length > 0) {
        domain = item.domain.trim();
      }
      if (item.metadata && typeof item.metadata === 'object' && !Array.isArray(item.metadata)) {
        for (const [k, v] of Object.entries(item.metadata as Record<string, unknown>)) {
          if (typeof v === 'string') {
            metadata[k] = v;
          }
        }
      }
    } else if (
      typeUrl === 'google.rpc.LocalizedMessage' ||
      typeUrl.endsWith('/google.rpc.LocalizedMessage')
    ) {
      if (
        typeof item.locale === 'string' &&
        item.locale.trim().length > 0 &&
        typeof item.message === 'string' &&
        item.message.trim().length > 0
      ) {
        localizedMessages[item.locale.trim()] = item.message.trim();
      }
    }
  }

  return { reason, domain, metadata, localizedMessages };
}

async function extractErrorInfo(response: Response): Promise<{
  message: string;
  body: unknown;
  details: ApiErrorDetails;
}> {
  const contentType = response.headers.get('content-type') ?? '';
  try {
    if (contentType.includes('json')) {
      const body: unknown = await response.json();
      if (body && typeof body === 'object') {
        const record = body as Record<string, unknown>;
        const parsedDetails = parseRpcDetails(record);
        let serverMessage: string | null = null;
        if (typeof record.error === 'string' && record.error.trim().length > 0) {
          serverMessage = record.error.trim();
        } else if (record.error && typeof record.error === 'object') {
          const nested = record.error as Record<string, unknown>;
          if (typeof nested.message === 'string' && nested.message.trim().length > 0) {
            serverMessage = nested.message.trim();
          }
        } else if (typeof record.message === 'string' && record.message.trim().length > 0) {
          serverMessage = record.message.trim();
        } else if (typeof record.detail === 'string' && record.detail.trim().length > 0) {
          serverMessage = record.detail.trim();
        }
        return {
          message: serverMessage ?? `Request failed (${response.status})`,
          body,
          details: {
            ...parsedDetails,
            hasServerMessage: serverMessage !== null,
          },
        };
      }
      return {
        message: `Request failed (${response.status})`,
        body,
        details: { hasServerMessage: false },
      };
    }
    const text = (await response.text()).trim();
    return {
      message:
        text.length > 0 ? text : response.statusText || `Request failed (${response.status})`,
      body: text,
      details: { hasServerMessage: text.length > 0 },
    };
  } catch {
    return {
      message: response.statusText || `Request failed (${response.status})`,
      body: null,
      details: { hasServerMessage: false },
    };
  }
}

interface HostFetchOptions extends RequestInit {
  skipAuthRedirect?: boolean;
}

export async function hostFetch(input: string, init?: HostFetchOptions): Promise<Response> {
  const { skipAuthRedirect, ...requestInit } = init ?? {};
  const headers = buildAuthHeaders(requestInit.headers);
  const response = await fetch(input, {
    ...requestInit,
    headers,
  });

  if (response.status === 401 && !skipAuthRedirect) {
    const { authToken } = useShellStore.getState();
    if (authToken) {
      useShellStore.getState().clearSession('session_expired');
    }
  }
  return response;
}

export async function hostFetchJson<T>(input: string, init?: HostFetchOptions): Promise<T> {
  const headers = new Headers(init?.headers);
  if (
    init?.body !== undefined &&
    !headers.has('Content-Type') &&
    !(init.body instanceof FormData)
  ) {
    headers.set('Content-Type', 'application/json');
  }
  const response = await hostFetch(input, { ...init, headers });
  if (!response.ok) {
    const { message, body, details } = await extractErrorInfo(response);
    throw new ApiError(response.status, message, body, details);
  }
  if (response.status === 204) {
    return undefined as T;
  }
  const text = await response.text();
  if (text.length === 0) {
    return undefined as T;
  }
  return JSON.parse(text) as T;
}

export async function authenticateUser(
  username: string,
  password: string,
): Promise<AuthenticateUserResponse> {
  const raw = await hostFetchJson<Partial<AuthenticateUserResponse>>(
    '/api/v1/sessions:authenticateUser',
    {
      method: 'POST',
      body: JSON.stringify({ username, password }),
      skipAuthRedirect: true,
    },
  );
  return {
    token: raw?.token ?? '',
    account: raw?.account ?? '',
    expireTime: raw?.expireTime || null,
  };
}

export async function revokeSession(): Promise<void> {
  const { authToken } = useShellStore.getState();
  if (!authToken) {
    return;
  }
  const response = await hostFetch('/api/v1/sessions:revokeSession', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({}),
    skipAuthRedirect: true,
  });
  if (!response.ok && response.status !== 401) {
    const { message, body, details } = await extractErrorInfo(response);
    throw new ApiError(response.status, message, body, details);
  }
}

export function combineSignals(primary: AbortSignal, secondary?: AbortSignal | null): AbortSignal {
  return secondary ? AbortSignal.any([primary, secondary]) : primary;
}
