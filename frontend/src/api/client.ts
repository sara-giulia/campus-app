import { API_PREFIX, API_URL } from './config'
import { ApiError, networkError, toApiError } from './errors'
import { accountSuspended, isSuspendedResponse } from './suspension'
import { AUTH_HEADERS, withSessionLock } from './session'
import { getTokens, hasSession, onLoginInAnotherTab, setTokens, type Tokens } from './tokens'

// The one place that talks to the API. Every page uses api.get/post/put/delete:
// - adds "Authorization: Bearer <token>" when the user is logged in;
// - gets a new access token (the API reads the refresh cookie) when there is none in memory, e.g. after
//   a page load, and a bit before it expires (it lives 15 minutes);
// - if the API still answers 401, refreshes once and repeats the request;
// - if the refresh is answered 401 Auth.InvalidRefreshToken, logs the user out (the tokens are cleared,
//   AuthProvider sees it). A network error, 429 or 5xx only fails this refresh: the "logged in" marker stays,
//   so the cookie is not left behind and a later request tries again;
// - turns error answers into ApiError { status, code, message };
// - a 401 Auth.AccountSuspended (here or on the refresh) logs the user out at once, without a refresh
//   (see suspension.ts).

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'

export interface RequestOptions {
  body?: unknown
  // false for login/register/refresh: no token, no refresh on 401.
  auth?: boolean
  signal?: AbortSignal
  // Extra headers, e.g. X-Visitor-Id.
  headers?: Record<string, string>
}

// Refresh this long before the token expires, so a request does not leave with a token
// that expires on the way.
const REFRESH_MARGIN_MS = 30_000

let refreshInFlight: Promise<boolean> | null = null

function expiresSoon(tokens: Tokens): boolean {
  return new Date(tokens.expiresAt).getTime() - Date.now() < REFRESH_MARGIN_MS
}

async function refreshIfNeeded(): Promise<void> {
  const tokens = getTokens()
  if (tokens ? expiresSoon(tokens) : hasSession()) await refreshTokens()
}

// Several requests can get a 401 at the same time; they all wait for the same refresh,
// because the API gives a new refresh token each time and the old one stops working.
export function refreshTokens(): Promise<boolean> {
  refreshInFlight ??= withSessionLock(doRefresh).finally(() => {
    refreshInFlight = null
  })
  return refreshInFlight
}

async function doRefresh(): Promise<boolean> {
  // Logged out meanwhile (here or in another tab).
  if (!hasSession()) return false

  let response: Response
  try {
    response = await fetch(`${API_URL}${API_PREFIX}/auth/refresh`, {
      method: 'POST',
      headers: AUTH_HEADERS,
      credentials: 'same-origin',
      // Finishes even if the page is closed or reloaded, so the browser still stores the new cookie.
      keepalive: true,
    })
  } catch {
    // API unreachable: keep the tokens, the user is not logged out because of a network error.
    return false
  }

  if (!response.ok) {
    if (await isSuspendedResponse(response)) accountSuspended()
    // Only this answer says the session is over; anything else (429, 5xx, a proxy page) may pass.
    else if (response.status === 401 && (await isInvalidRefreshResponse(response))) setTokens(null)
    return false
  }

  setTokens((await response.json()) as Tokens)
  return true
}

// 401 Auth.InvalidRefreshToken: the cookie is unknown, expired, used up or revoked.
const INVALID_REFRESH_TOKEN = 'Auth.InvalidRefreshToken'

async function isInvalidRefreshResponse(response: Response): Promise<boolean> {
  try {
    const body = (await response.clone().json()) as { code?: string }
    return body.code === INVALID_REFRESH_TOKEN
  } catch {
    return false
  }
}

onLoginInAnotherTab(() => void refreshTokens())

async function send(method: Method, path: string, options: RequestOptions): Promise<Response> {
  const headers: Record<string, string> = { Accept: 'application/json', ...options.headers }
  // A FormData body (file upload) sets its own multipart Content-Type with the boundary.
  const isForm = options.body instanceof FormData
  if (options.body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  let body: BodyInit | undefined
  if (isForm) body = options.body as FormData
  else if (options.body !== undefined) body = JSON.stringify(options.body)

  if (options.auth !== false) {
    const tokens = getTokens()
    if (tokens) headers.Authorization = `Bearer ${tokens.token}`
  }

  try {
    return await fetch(`${API_URL}${API_PREFIX}${path}`, {
      method,
      headers,
      body,
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw networkError()
  }
}

export async function request<T>(method: Method, path: string, options: RequestOptions = {}): Promise<T> {
  const useAuth = options.auth !== false

  if (useAuth) await refreshIfNeeded()

  let response = await send(method, path, options)

  if (response.status === 401 && useAuth && getTokens()) {
    if (await isSuspendedResponse(response)) accountSuspended()
    else if (await refreshTokens()) response = await send(method, path, options)
  }

  if (!response.ok) throw await toApiError(response)

  // 201 without a body, 204 No Content
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

// For an answer that is read as a stream (Server-Sent Events, see features/live): the same token
// handling as request(), but the body is left to the caller, who reads it while it stays open.
export async function openStream(path: string, signal: AbortSignal): Promise<Response> {
  await refreshIfNeeded()

  let response = await send('GET', path, { signal })

  if (response.status === 401 && getTokens()) {
    if (await isSuspendedResponse(response)) accountSuspended()
    else if (await refreshTokens()) response = await send('GET', path, { signal })
  }

  if (!response.ok) throw await toApiError(response)
  return response
}

export const api = {
  get: <T>(path: string, options?: RequestOptions) => request<T>('GET', path, options),
  post: <T>(path: string, body?: unknown, options?: RequestOptions) => request<T>('POST', path, { ...options, body }),
  put: <T>(path: string, body?: unknown, options?: RequestOptions) => request<T>('PUT', path, { ...options, body }),
  delete: <T>(path: string, options?: RequestOptions) => request<T>('DELETE', path, options),
}

export { ApiError }
