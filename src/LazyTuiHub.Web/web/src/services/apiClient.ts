import { useShellStore } from '../state/shellStore';
import type { AuthenticateUserResponse } from '../types/api';

export class ApiError extends Error {
  readonly status: number;
  readonly body: unknown;

  constructor(status: number, message: string, body?: unknown) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.body = body;
  }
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

export async function extractErrorMessage(
  response: Response,
): Promise<{ message: string; body: unknown }> {
  const contentType = response.headers.get('content-type') ?? '';
  try {
    if (contentType.includes('application/json')) {
      const body: unknown = await response.json();
      if (body && typeof body === 'object') {
        const record = body as Record<string, unknown>;
        if (typeof record.error === 'string' && record.error.trim().length > 0) {
          return { message: record.error, body };
        }
        if (typeof record.message === 'string' && record.message.trim().length > 0) {
          return { message: record.message, body };
        }
        if (typeof record.detail === 'string' && record.detail.trim().length > 0) {
          return { message: record.detail, body };
        }
      }
      return { message: `Request failed (${response.status})`, body };
    }
    const text = (await response.text()).trim();
    return {
      message:
        text.length > 0 ? text : response.statusText || `Request failed (${response.status})`,
      body: text,
    };
  } catch {
    return {
      message: response.statusText || `Request failed (${response.status})`,
      body: null,
    };
  }
}

export interface HostFetchOptions extends RequestInit {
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
      useShellStore
        .getState()
        .clearSession('Your session expired or was revoked. Please sign in again.');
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
    const { message, body } = await extractErrorMessage(response);
    throw new ApiError(response.status, message, body);
  }
  if (response.status === 204) {
    return undefined as T;
  }
  return (await response.json()) as T;
}

export async function authenticateUser(
  username: string,
  password: string,
): Promise<AuthenticateUserResponse> {
  const response = await fetch('/v1/sessions:authenticateUser', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ username, password }),
  });
  if (!response.ok) {
    const { message, body } = await extractErrorMessage(response);
    throw new ApiError(response.status, message, body);
  }
  return (await response.json()) as AuthenticateUserResponse;
}

export async function revokeSession(): Promise<void> {
  const { authToken } = useShellStore.getState();
  if (!authToken) {
    return;
  }
  const response = await fetch('/v1/sessions:revokeSession', {
    method: 'POST',
    headers: buildAuthHeaders({ 'Content-Type': 'application/json' }),
    body: JSON.stringify({}),
  });
  if (!response.ok && response.status !== 401) {
    const { message, body } = await extractErrorMessage(response);
    throw new ApiError(response.status, message, body);
  }
}

export function combineSignals(primary: AbortSignal, secondary?: AbortSignal | null): AbortSignal {
  if (!secondary) {
    return primary;
  }
  if (typeof AbortSignal.any === 'function') {
    return AbortSignal.any([primary, secondary]);
  }
  const controller = new AbortController();
  const abort = () => controller.abort();
  if (primary.aborted || secondary.aborted) {
    controller.abort();
    return controller.signal;
  }
  primary.addEventListener('abort', abort, { once: true });
  secondary.addEventListener('abort', abort, { once: true });
  return controller.signal;
}
