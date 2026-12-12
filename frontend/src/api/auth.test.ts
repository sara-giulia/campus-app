import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from './client'
import { logout } from './auth'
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
