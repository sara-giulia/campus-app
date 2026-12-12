import { render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { SESSION_KEY, getTokens, setTokens } from '../../api/tokens'
import { AuthProvider } from './AuthProvider'

const INVALID_REFRESH = { code: 'Auth.InvalidRefreshToken', message: 'The refresh token is not valid.' }

function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

function renderProvider() {
  return render(
    <AuthProvider>
      <p>app</p>
    </AuthProvider>,
  )
}

// Session restore after a page load: the marker is in localStorage, the access token is gone from memory.
describe('AuthProvider restore', () => {
  beforeEach(() => {
    setTokens(null)
    localStorage.setItem(SESSION_KEY, 'marker')
  })

  it('given a marker when the refresh works then shows the app with the new token', async () => {
    const tokens = { token: 'a.b.c', expiresAt: '2999-01-01T00:00:00Z' }
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse(200, tokens)))

    renderProvider()

    expect(await screen.findByText('app')).toBeInTheDocument()
    expect(getTokens()).toEqual(tokens)
    expect(localStorage.getItem(SESSION_KEY)).not.toBeNull()
  })

  it('given a marker when the refresh answers 401 Auth.InvalidRefreshToken then logs out', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse(401, INVALID_REFRESH)))

    renderProvider()

    expect(await screen.findByText('app')).toBeInTheDocument()
    expect(localStorage.getItem(SESSION_KEY)).toBeNull()
  })

  it.each([
    ['a network error', () => Promise.reject(new TypeError('Failed to fetch'))],
    ['a 429', () => Promise.resolve(jsonResponse(429, { status: 429 }))],
    ['a 503', () => Promise.resolve(jsonResponse(503, { status: 503 }))],
  ])('given a marker when the refresh fails with %s then keeps the marker', async (_name, answer) => {
    vi.stubGlobal('fetch', vi.fn(answer))

    renderProvider()

    expect(await screen.findByText('app')).toBeInTheDocument()
    expect(localStorage.getItem(SESSION_KEY)).toBe('marker')
  })

  it('given a marker when the refresh throws then shows the app and keeps the marker', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('not json', { status: 200 })))

    renderProvider()

    await waitFor(() => expect(screen.getByText('app')).toBeInTheDocument())
    expect(localStorage.getItem(SESSION_KEY)).toBe('marker')
  })

  it('given no marker when it renders then shows the app without calling the api', () => {
    localStorage.clear()
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)

    renderProvider()

    expect(screen.getByText('app')).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })
})
