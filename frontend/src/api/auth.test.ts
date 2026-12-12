import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from './client'
import {
  forgotPassword,
  googleSignIn,
  login,
  logout,
  register,
  resendTwoFactorCode,
  resetPassword,
  updateTwoFactor,
  verifyTwoFactorCode,
} from './auth'
import { disablePush } from '../push/subscription'
import { getTokens, hasSession, setTokens, SESSION_KEY } from './tokens'

vi.mock('./client', () => import('../test/apiClient'))
vi.mock('../push/subscription', () => ({ disablePush: vi.fn() }))

const TOKENS = { token: 'access-1', expiresAt: '2999-01-01T00:00:00Z' }
const LOGOUT_HEADERS = { 'X-CampusMarket-Auth': '1' }

describe('logout', () => {
  beforeEach(() => {
    vi.mocked(disablePush).mockResolvedValue('off')
    vi.mocked(api.post).mockResolvedValue(undefined)
  })

  it('given a logged in member when logging out then calls the endpoint and clears the local state', async () => {
    setTokens(TOKENS)

    await logout()

    expect(disablePush).toHaveBeenCalledTimes(1)
    expect(api.post).toHaveBeenCalledWith('/auth/logout', undefined, { auth: false, headers: LOGOUT_HEADERS })
    expect(getTokens()).toBeNull()
    expect(hasSession()).toBe(false)
  })

  // The cookie can exist even if the marker was cleared: the endpoint must still remove it.
  it('given no marker in localStorage when logging out then still calls the endpoint', async () => {
    expect(localStorage.getItem(SESSION_KEY)).toBeNull()

    await logout()

    expect(disablePush).not.toHaveBeenCalled()
    expect(api.post).toHaveBeenCalledWith('/auth/logout', undefined, { auth: false, headers: LOGOUT_HEADERS })
    expect(getTokens()).toBeNull()
    expect(hasSession()).toBe(false)
  })

  it('given the api cannot be reached when logging out then ignores the error and clears the local state', async () => {
    setTokens(TOKENS)
    vi.mocked(api.post).mockRejectedValue(new TypeError('Failed to fetch'))

    await expect(logout()).resolves.toBeUndefined()

    expect(getTokens()).toBeNull()
    expect(hasSession()).toBe(false)
  })

  it('given the push cleanup fails when logging out then still calls the endpoint and clears the state', async () => {
    setTokens(TOKENS)
    vi.mocked(disablePush).mockRejectedValue(new Error('push failed'))

    await logout()

    expect(api.post).toHaveBeenCalledTimes(1)
    expect(hasSession()).toBe(false)
  })
})

describe('login', () => {
  beforeEach(() => setTokens(null))

  it('given tokens in the answer when login completes then starts a session', async () => {
    vi.mocked(api.post).mockResolvedValue({
      token: TOKENS.token,
      expiresAt: TOKENS.expiresAt,
      requiresTwoFactor: false,
      challengeId: null,
    })

    const result = await login('a@b.c', 'secret')

    expect(result).toEqual({ kind: 'loggedIn' })
    expect(getTokens()).toEqual(TOKENS)
    expect(api.post).toHaveBeenCalledWith('/auth/login', { email: 'a@b.c', password: 'secret' }, { auth: false })
  })

  it('given a two-factor challenge when login completes then returns the challenge id without tokens', async () => {
    vi.mocked(api.post).mockResolvedValue({
      token: null,
      expiresAt: null,
      requiresTwoFactor: true,
      challengeId: 'ch-1',
    })

    const result = await login('a@b.c', 'secret')

    expect(result).toEqual({ kind: 'twoFactor', challengeId: 'ch-1' })
    expect(getTokens()).toBeNull()
  })

  it('given an empty answer when login completes then throws', async () => {
    vi.mocked(api.post).mockResolvedValue({
      token: null,
      expiresAt: null,
      requiresTwoFactor: false,
      challengeId: null,
    })

    await expect(login('a@b.c', 'secret')).rejects.toThrow(/tokens or a two-factor challenge/)
  })

  it('given requiresTwoFactor without a challenge id when login completes then throws', async () => {
    vi.mocked(api.post).mockResolvedValue({
      token: null,
      expiresAt: null,
      requiresTwoFactor: true,
      challengeId: null,
    })

    await expect(login('a@b.c', 'secret')).rejects.toThrow(/tokens or a two-factor challenge/)
  })
})

describe('googleSignIn', () => {
  beforeEach(() => setTokens(null))

  it('given tokens in the answer when sign-in completes then starts a session', async () => {
    vi.mocked(api.post).mockResolvedValue({
      token: TOKENS.token,
      expiresAt: TOKENS.expiresAt,
      requiresTwoFactor: false,
      challengeId: null,
    })

    const result = await googleSignIn('google-id-token')

    expect(result).toEqual({ kind: 'loggedIn' })
    expect(getTokens()).toEqual(TOKENS)
    expect(api.post).toHaveBeenCalledWith('/auth/google', { idToken: 'google-id-token' }, { auth: false })
  })

  it('given a two-factor challenge when sign-in completes then returns the challenge id', async () => {
    vi.mocked(api.post).mockResolvedValue({
      token: null,
      expiresAt: null,
      requiresTwoFactor: true,
      challengeId: 'ch-2',
    })

    await expect(googleSignIn('x')).resolves.toEqual({ kind: 'twoFactor', challengeId: 'ch-2' })
  })
})

describe('verifyTwoFactorCode', () => {
  beforeEach(() => setTokens(null))

  it('given tokens in the answer when the code is verified then starts a session', async () => {
    vi.mocked(api.post).mockResolvedValue(TOKENS)

    await verifyTwoFactorCode('ch-1', '123456')

    expect(getTokens()).toEqual(TOKENS)
    expect(api.post).toHaveBeenCalledWith('/auth/login/verify-code', { challengeId: 'ch-1', code: '123456' }, { auth: false })
  })
})

describe('resendTwoFactorCode', () => {
  it('given a challenge id when the code is resent then calls the endpoint', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)

    await resendTwoFactorCode('ch-1')

    expect(api.post).toHaveBeenCalledWith('/auth/login/resend-code', { challengeId: 'ch-1' }, { auth: false })
  })
})

describe('register', () => {
  it('given a register request when it completes then calls the endpoint and returns the member', async () => {
    const member = {
      id: 'm-1',
      name: 'Ana',
      email: 'a@b.c',
      role: 'Student' as const,
      createdAt: '2026-12-12T00:00:00Z',
    }
    vi.mocked(api.post).mockResolvedValue(member)

    const result = await register({
      name: 'Ana',
      email: 'a@b.c',
      password: 'pass',
      confirmPassword: 'pass',
    })

    expect(result).toEqual(member)
    expect(api.post).toHaveBeenCalledWith(
      '/auth/register',
      { name: 'Ana', email: 'a@b.c', password: 'pass', confirmPassword: 'pass' },
      { auth: false },
    )
  })
})

describe('forgotPassword', () => {
  it('given an email when it is sent then calls the endpoint', async () => {
    vi.mocked(api.post).mockResolvedValue({ message: 'ok' })

    const result = await forgotPassword('a@b.c')

    expect(result).toEqual({ message: 'ok' })
    expect(api.post).toHaveBeenCalledWith('/auth/forgot-password', { email: 'a@b.c' }, { auth: false })
  })
})

describe('resetPassword', () => {
  it('given a token and a new password when it is sent then calls the endpoint', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)

    await resetPassword({ token: 't', newPassword: 'n', confirmNewPassword: 'n' })

    expect(api.post).toHaveBeenCalledWith(
      '/auth/reset-password',
      { token: 't', newPassword: 'n', confirmNewPassword: 'n' },
      { auth: false },
    )
  })
})

describe('updateTwoFactor', () => {
  it('given a request when it is sent then calls the put endpoint', async () => {
    vi.mocked(api.put).mockResolvedValue(undefined)

    await updateTwoFactor({ enabled: true, currentPassword: 'p' })

    expect(api.put).toHaveBeenCalledWith('/members/me/two-factor', { enabled: true, currentPassword: 'p' })
  })
})
