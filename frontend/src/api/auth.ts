import { pushBackend } from '../push/backend'
import { disablePush } from '../push/subscription'
import { api } from './client'
import { AUTH_HEADERS, withSessionLock } from './session'
import { hasSession, setTokens, startSession, type Tokens } from './tokens'

// The /api/v1/auth endpoints. Pages do not call these directly:
// login and logout go through useAuth(), so the menu updates too.

export interface RegisterRequest {
  name: string
  email: string
  password: string
  confirmPassword: string
}

export interface RegisterResponse {
  id: string
  name: string
  email: string
  role: 'Student' | 'Admin'
  createdAt: string
}

// POST /auth/login answers either with tokens (one-step login) or with a
// two-factor challenge id when the member needs to enter an email code first.
interface LoginResponse {
  token: string | null
  expiresAt: string | null
  requiresTwoFactor: boolean
  challengeId: string | null
}

// What LoginPage needs to know after step one: go straight into the app, or move to the
// 6-digit code step. Returning the challenge id in the "twoFactor" case keeps the tokens
// out of the component state (they never land there) when a code is required.
export type LoginStartResult =
  | { kind: 'loggedIn' }
  | { kind: 'twoFactor'; challengeId: string }

export async function login(email: string, password: string): Promise<LoginStartResult> {
  const response = await api.post<LoginResponse>('/auth/login', { email, password }, { auth: false })
  return consumeLoginResponse(response)
}

// POST /auth/google: takes the Google ID token minted in the browser by Google Identity
// Services (the "credential" string), and returns the same shape as /auth/login, so the
// 2FA policy applies to Google sign-in too (admins still get an email code).
export async function googleSignIn(idToken: string): Promise<LoginStartResult> {
  const response = await api.post<LoginResponse>('/auth/google', { idToken }, { auth: false })
  return consumeLoginResponse(response)
}

// Shared between /auth/login and /auth/google because the API returns the same envelope:
// either tokens (one-step sign-in) or a 2FA challenge id. Keeping it here avoids
// duplicating the token-persistence rules and the "did the server answer anything?" check.
function consumeLoginResponse(response: LoginResponse): LoginStartResult {
  if (response.requiresTwoFactor && response.challengeId) {
    return { kind: 'twoFactor', challengeId: response.challengeId }
  }
  if (response.token && response.expiresAt) {
    startSession({ token: response.token, expiresAt: response.expiresAt })
    return { kind: 'loggedIn' }
  }
  throw new Error('The server answer did not contain tokens or a two-factor challenge.')
}

export async function verifyTwoFactorCode(challengeId: string, code: string): Promise<void> {
  const tokens = await api.post<Tokens>('/auth/login/verify-code', { challengeId, code }, { auth: false })
  startSession(tokens)
}

export function resendTwoFactorCode(challengeId: string): Promise<void> {
  return api.post<void>('/auth/login/resend-code', { challengeId }, { auth: false })
}

export function register(body: RegisterRequest): Promise<RegisterResponse> {
  return api.post<RegisterResponse>('/auth/register', body, { auth: false })
}

export interface ForgotPasswordResponse {
  message: string
}

export function forgotPassword(email: string): Promise<ForgotPasswordResponse> {
  return api.post<ForgotPasswordResponse>('/auth/forgot-password', { email }, { auth: false })
}

export interface ResetPasswordRequest {
  token: string
  newPassword: string
  confirmNewPassword: string
}

export function resetPassword(body: ResetPasswordRequest): Promise<void> {
  return api.post<void>('/auth/reset-password', body, { auth: false })
}

export interface UpdateTwoFactorRequest {
  enabled: boolean
  currentPassword: string
}

export function updateTwoFactor(body: UpdateTwoFactorRequest): Promise<void> {
  return api.put<void>('/members/me/two-factor', body)
}

// Revokes the refresh token on the server (which also removes the cookie), then forgets the access token.
// The endpoint is always called: the cookie can exist even when the localStorage marker is gone (cleared by
// the user, or by another tab). A failed call (API down, 401) is ignored: the local logout happens anyway.
export async function logout(): Promise<void> {
  // This browser stops getting the member's notifications (someone else may use it next).
  if (hasSession()) await disablePush(pushBackend).catch(() => {})
  try {
    // Under the lock, so no refresh replaces the cookie while the logout is on its way.
    await withSessionLock(async () => {
      await api.post<void>('/auth/logout', undefined, { auth: false, headers: AUTH_HEADERS })
    })
  } catch {
    // Nothing to do: the user is logged out locally anyway.
  } finally {
    // Not inside the lock: the caller must continue (navigate to "/") before React renders the logged-out
    // state, or RequireAuth on /logout sends the user to /login first.
    setTokens(null)
  }
}
