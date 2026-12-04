import createClient, { type Middleware } from 'openapi-fetch';
import { ApiError } from './ApiError';
import type { paths } from './schema';

export const XSRF_COOKIE_NAME = 'XSRF-TOKEN';
export const XSRF_HEADER_NAME = 'X-XSRF-TOKEN';

const SAFE_METHODS = new Set(['GET', 'HEAD', 'OPTIONS', 'TRACE']);

type UnauthorizedHandler = () => void;

let unauthorizedHandler: UnauthorizedHandler | undefined;

/**
 * Registers what happens when an API call answers 401 (clear cached data, go to the login page).
 * Returns a function that unregisters the handler.
 */
export function onUnauthorized(handler: UnauthorizedHandler): () => void {
  unauthorizedHandler = handler;
  return () => {
    if (unauthorizedHandler === handler) {
      unauthorizedHandler = undefined;
    }
  };
}

export function readCookie(name: string): string | undefined {
  const prefix = `${name}=`;
  const entry = document.cookie.split('; ').find((cookie) => cookie.startsWith(prefix));
  return entry === undefined ? undefined : decodeURIComponent(entry.slice(prefix.length));
}

export const ANTIFORGERY_PATH = '/api/auth/antiforgery';

const ANTIFORGERY_INVALID_CODE = 'Common.AntiforgeryTokenInvalid';

let pendingTokenRequest: Promise<unknown> | undefined;

/** Copies of mutating requests (by middleware request id), so one can be retried with a fresh token. */
const retryableRequests = new Map<string, Request>();

/** The XSRF cookie is issued by the API on demand; fetch it if the browser has none (or a stale one). */
async function readOrRequestXsrfToken(forceRefresh = false): Promise<string | undefined> {
  const token = readCookie(XSRF_COOKIE_NAME);
  if (token !== undefined && !forceRefresh) {
    return token;
  }
  pendingTokenRequest ??= globalThis
    .fetch(new URL(ANTIFORGERY_PATH, globalThis.location.origin), { credentials: 'same-origin' })
    .finally(() => {
      pendingTokenRequest = undefined;
    });
  await pendingTokenRequest;
  return readCookie(XSRF_COOKIE_NAME);
}

async function isAntiforgeryRejection(response: Response): Promise<boolean> {
  if (response.status !== 400) {
    return false;
  }
  const body: unknown = await response
    .clone()
    .json()
    .catch(() => undefined);
  return (
    typeof body === 'object' &&
    body !== null &&
    'code' in body &&
    body.code === ANTIFORGERY_INVALID_CODE
  );
}

const xsrfMiddleware: Middleware = {
  async onRequest({ request, id }) {
    if (SAFE_METHODS.has(request.method)) {
      return undefined;
    }
    const token = await readOrRequestXsrfToken();
    if (token !== undefined) {
      request.headers.set(XSRF_HEADER_NAME, token);
    }
    retryableRequests.set(id, request.clone());
    return request;
  },
  // The token is bound to the signed-in user. If the session ended without this page noticing (cookie expired,
  // signed out in another tab), the stored token no longer matches: get a fresh one and retry once.
  async onResponse({ response, id }) {
    const original = retryableRequests.get(id);
    retryableRequests.delete(id);
    if (original === undefined || !(await isAntiforgeryRejection(response))) {
      return undefined;
    }
    const token = await readOrRequestXsrfToken(true);
    if (token === undefined) {
      return undefined;
    }
    original.headers.set(XSRF_HEADER_NAME, token);
    return globalThis.fetch(original);
  },
  onError({ id }) {
    retryableRequests.delete(id);
  },
};

const unauthorizedMiddleware: Middleware = {
  onResponse({ request, response }) {
    // /api/auth endpoints answer 401 as part of their contract (wrong password, not logged in yet);
    // the auth feature handles those itself.
    if (response.status === 401 && !new URL(request.url).pathname.startsWith('/api/auth/')) {
      unauthorizedHandler?.();
    }
    return undefined;
  },
};

export function createApiClient<Paths extends object>() {
  const client = createClient<Paths>({
    // Same origin: in development Vite proxies /api to the backend, in production the API serves the SPA.
    baseUrl: globalThis.location.origin,
    credentials: 'same-origin',
    // Resolve fetch per call so test interceptors (MSW) installed after module load are honoured.
    fetch: (request) => globalThis.fetch(request),
  });
  client.use(xsrfMiddleware, unauthorizedMiddleware);
  return client;
}

/** Typed client for the CoachDili API. Use it only from feature `api.ts` files, wrapped in TanStack Query hooks. */
export const api = createApiClient<paths>();

type FetchResult<T> =
  | { data: T; error?: never; response: Response }
  | { data?: never; error: unknown; response: Response };

/** Returns the response data or throws an {@link ApiError} built from the ProblemDetails body. */
export async function unwrap<T>(request: Promise<FetchResult<T>>): Promise<T> {
  const { data, error, response } = await request;
  if (!response.ok) {
    throw ApiError.fromResponse(response.status, error);
  }
  return data as T;
}
