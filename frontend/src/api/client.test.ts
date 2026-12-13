import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError, openStream, refreshTokens } from './client'
import { API_PREFIX, API_URL } from './config'
import { isAccountSuspended } from './suspension'
import { getTokens, hasSession, SESSION_KEY, setTokens, type Tokens } from './tokens'

const FRESH: Tokens = { token: 'access-1', expiresAt: '2999-01-01T00:00:00Z' }
const EXPIRED: Tokens = { token: 'access-old', expiresAt: '2000-01-01T00:00:00Z' }
const RENEWED: Tokens = { token: 'access-2', expiresAt: '2999-01-02T00:00:00Z' }
const LISTING = { id: 'l-1', title: 'Calculator Casio fx-991' }
const REFRESH_URL = `${API_URL}${API_PREFIX}/auth/refresh`

function url(path: string): string {
  return `${API_URL}${API_PREFIX}${path}`
}

function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

// The answers of the API, one per call, in order; anything that is not a Response is what fetch throws
// (a TypeError when the API is down, a DOMException on abort). Returns the fetch double to assert the calls.
function server(...responses: (Response | Error | DOMException)[]) {
  const fetchMock = vi.fn<typeof fetch>()
  for (const response of responses) {
    if (response instanceof Response) fetchMock.mockResolvedValueOnce(response)
    else fetchMock.mockRejectedValueOnce(response)
  }
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

// The refresh token is in the HttpOnly cookie: the request has no body, only the guard header.
const REFRESH_REQUEST = {
  method: 'POST',
  headers: { 'X-CampusMarket-Auth': '1' },
  credentials: 'same-origin',
  keepalive: true,
}

const INVALID_REFRESH = { code: 'Auth.InvalidRefreshToken', message: 'The refresh token is not valid.' }

// What fetch gets for a GET; with a token, pass bearer(token) as the extra headers.
function getRequest(extraHeaders: Record<string, string> = {}) {
  return {
    method: 'GET',
    headers: { Accept: 'application/json', ...extraHeaders },
    body: undefined,
    signal: undefined,
  }
}

function bearer(token: string): Record<string, string> {
  return { Authorization: `Bearer ${token}` }
}

describe('client', () => {
  // The access token lives in module memory, which a test must not hand to the next one.
  beforeEach(() => setTokens(null))

  it('given a visitor when a json answer comes then returns it without a token', async () => {
    const fetchMock = server(jsonResponse(200, LISTING))

    const result = await api.get('/listings/l-1')

    expect(result).toEqual(LISTING)
    expect(fetchMock).toHaveBeenCalledWith(url('/listings/l-1'), getRequest())
  })

  it('given a logged in member when a request is sent then adds the bearer token', async () => {
    setTokens(FRESH)
    const fetchMock = server(jsonResponse(200, LISTING))

    await api.get('/listings/l-1')

    expect(fetchMock).toHaveBeenCalledWith(url('/listings/l-1'), getRequest(bearer(FRESH.token)))
  })

  it('given a body and extra headers when a post is sent then sends them as json', async () => {
    const fetchMock = server(jsonResponse(201, { id: 'l-1' }))

    const result = await api.post('/listings', { title: LISTING.title }, { headers: { 'X-Visitor-Id': 'v-1' } })

    expect(result).toEqual({ id: 'l-1' })
    expect(fetchMock).toHaveBeenCalledWith(url('/listings'), {
      method: 'POST',
      headers: { Accept: 'application/json', 'X-Visitor-Id': 'v-1', 'Content-Type': 'application/json' },
      body: JSON.stringify({ title: LISTING.title }),
      signal: undefined,
    })
  })

  it('given a form data body when a post is sent then lets the browser set the content type', async () => {
    const fetchMock = server(new Response(null, { status: 204 }))
    const form = new FormData()
    form.append('file', new Blob(['x']), 'photo.jpg')

    await api.post('/listings/l-1/photos', form)

    expect(fetchMock).toHaveBeenCalledWith(url('/listings/l-1/photos'), {
      method: 'POST',
      headers: { Accept: 'application/json' },
      body: form,
      signal: undefined,
    })
  })

  it('given an answer without a body when a put is sent then returns undefined', async () => {
    const fetchMock = server(new Response(null, { status: 204 }))

    const result = await api.put('/listings/l-1', { title: LISTING.title })

    expect(result).toBeUndefined()
    expect(fetchMock).toHaveBeenCalledWith(url('/listings/l-1'), expect.objectContaining({ method: 'PUT' }))
  })

  it('given an answer without a body when a delete is sent then returns undefined', async () => {
    const fetchMock = server(new Response(null, { status: 204 }))

    const result = await api.delete('/members/me/favorites/l-1')

    expect(result).toBeUndefined()
    expect(fetchMock).toHaveBeenCalledWith(url('/members/me/favorites/l-1'), expect.objectContaining({ method: 'DELETE' }))
  })

  it('given a request without auth when tokens exist then sends no token', async () => {
    setTokens(FRESH)
    const fetchMock = server(jsonResponse(200, LISTING))

    await api.get('/categories', { auth: false })

    expect(fetchMock).toHaveBeenCalledWith(url('/categories'), getRequest())
  })

  it('given a handler error body when the api answers then throws an api error with its code and message', async () => {
    server(jsonResponse(409, { code: 'Listing.Sold', message: 'The listing is sold.' }))

    const request = api.post('/listings/l-1/reservations')

    await expect(request).rejects.toEqual(new ApiError(409, 'Listing.Sold', 'The listing is sold.'))
  })

  it('given a problem details body when the api answers then throws an api error with the detail', async () => {
    server(jsonResponse(500, { title: 'Server error', detail: 'Something broke.', status: 500 }))

    const request = api.get('/listings')

    await expect(request).rejects.toEqual(new ApiError(500, 'Http.500', 'Something broke.'))
  })

  it('given the api cannot be reached when a request is sent then throws the network error', async () => {
    server(new TypeError('Failed to fetch'))

    const request = api.get('/listings')

    await expect(request).rejects.toMatchObject({ status: 0, code: 'Network.Unreachable' })
  })

  it('given the request is aborted when a request is sent then rethrows the abort', async () => {
    const abort = new DOMException('The operation was aborted.', 'AbortError')
    server(abort)

    const request = api.get('/listings', { signal: AbortSignal.abort() })

    await expect(request).rejects.toBe(abort)
  })

  it('given a visitor when the api answers 401 then throws without a refresh', async () => {
    const fetchMock = server(jsonResponse(401, { code: 'Auth.InvalidCredentials', message: 'Wrong password.' }))

    const request = api.post('/auth/login', { email: 'a@b.c' }, { auth: false })

    await expect(request).rejects.toEqual(new ApiError(401, 'Auth.InvalidCredentials', 'Wrong password.'))
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('given a token the api rejects when the refresh works then repeats the request with the new token', async () => {
    setTokens(FRESH)
    const fetchMock = server(new Response(null, { status: 401 }), jsonResponse(200, RENEWED), jsonResponse(200, LISTING))

    const result = await api.get('/listings/l-1')

    expect(result).toEqual(LISTING)
    expect(getTokens()).toEqual(RENEWED)
    expect(fetchMock).toHaveBeenNthCalledWith(2, REFRESH_URL, REFRESH_REQUEST)
    expect(fetchMock).toHaveBeenNthCalledWith(3, url('/listings/l-1'), getRequest(bearer(RENEWED.token)))
  })

  it('given a token the api rejects when the refresh is refused then logs out and throws the 401', async () => {
    setTokens(FRESH)
    const fetchMock = server(new Response(null, { status: 401 }), jsonResponse(401, INVALID_REFRESH))

    const request = api.get('/members/me')

    await expect(request).rejects.toMatchObject({ status: 401, code: 'Http.401' })
    expect(getTokens()).toBeNull()
    expect(fetchMock).toHaveBeenCalledTimes(2)
  })

  it('given a token the api rejects when the refresh cannot reach the api then keeps the tokens and throws the 401', async () => {
    setTokens(FRESH)
    server(new Response(null, { status: 401 }), new TypeError('Failed to fetch'))

    const request = api.get('/members/me')

    await expect(request).rejects.toMatchObject({ status: 401, code: 'Http.401' })
    expect(getTokens()).toEqual(FRESH)
  })

  it('given a suspended account when the api answers 401 then logs out without a refresh', async () => {
    setTokens(FRESH)
    const fetchMock = server(jsonResponse(401, { code: 'Auth.AccountSuspended', message: 'Suspended.' }))

    const request = api.get('/members/me')

    await expect(request).rejects.toEqual(new ApiError(401, 'Auth.AccountSuspended', 'Suspended.'))
    expect(getTokens()).toBeNull()
    expect(isAccountSuspended()).toBe(true)
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('given a token about to expire when a request is sent then refreshes it first', async () => {
    setTokens(EXPIRED)
    const fetchMock = server(jsonResponse(200, RENEWED), jsonResponse(200, LISTING))

    await api.get('/listings/l-1')

    expect(fetchMock).toHaveBeenNthCalledWith(1, REFRESH_URL, REFRESH_REQUEST)
    expect(fetchMock).toHaveBeenNthCalledWith(2, url('/listings/l-1'), getRequest(bearer(RENEWED.token)))
  })

  it('given a suspended account when the refresh answers then logs out', async () => {
    setTokens(EXPIRED)
    server(jsonResponse(401, { code: 'Auth.AccountSuspended', message: 'Suspended.' }), jsonResponse(200, LISTING))

    await api.get('/categories')

    expect(getTokens()).toBeNull()
    expect(isAccountSuspended()).toBe(true)
  })

  it('given a refresh answered 401 Auth.InvalidRefreshToken when it runs then clears the session', async () => {
    setTokens(FRESH)
    server(jsonResponse(401, INVALID_REFRESH))

    const refreshed = await refreshTokens()

    expect(refreshed).toBe(false)
    expect(getTokens()).toBeNull()
    expect(hasSession()).toBe(false)
  })

  it.each([
    ['another 401 code', () => jsonResponse(401, { code: 'Auth.Other', message: 'x' })],
    ['a 401 without a body', () => new Response(null, { status: 401 })],
    ['a 429', () => jsonResponse(429, { title: 'Too many requests', status: 429 })],
    ['a 500', () => jsonResponse(500, { title: 'Server error', status: 500 })],
    ['a 503 page that is not json', () => new Response('<html>Bad gateway</html>', { status: 503 })],
    ['a 400 with the invalid code', () => jsonResponse(400, INVALID_REFRESH)],
  ])('given a refresh answered with %s when it runs then keeps the session', async (_name, answer) => {
    setTokens(FRESH)
    server(answer())

    const refreshed = await refreshTokens()

    expect(refreshed).toBe(false)
    expect(getTokens()).toEqual(FRESH)
    expect(hasSession()).toBe(true)
  })

  it('given a refresh that cannot reach the api when it runs then keeps the marker and the token', async () => {
    setTokens(FRESH)
    server(new TypeError('Failed to fetch'))

    const refreshed = await refreshTokens()

    expect(refreshed).toBe(false)
    expect(getTokens()).toEqual(FRESH)
    expect(hasSession()).toBe(true)
  })

  it('given only the marker when a request is sent then restores the token from the cookie', async () => {
    setTokens(FRESH)
    setTokens(null)
    localStorage.setItem('campusmarket.session', 'marker')
    const fetchMock = server(jsonResponse(200, RENEWED), jsonResponse(200, LISTING))

    await api.get('/listings/l-1')

    expect(fetchMock).toHaveBeenNthCalledWith(1, REFRESH_URL, REFRESH_REQUEST)
    expect(getTokens()).toEqual(RENEWED)
  })

  it('given no tokens when a refresh is asked then returns false without calling the api', async () => {
    const fetchMock = server()

    const refreshed = await refreshTokens()

    expect(refreshed).toBe(false)
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('given two refreshes at the same time when they run then the api is asked once', async () => {
    setTokens(FRESH)
    const fetchMock = server(jsonResponse(200, RENEWED))

    const results = await Promise.all([refreshTokens(), refreshTokens()])

    expect(results).toEqual([true, true])
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('given an open stream when the api answers then returns the response', async () => {
    setTokens(FRESH)
    const stream = new Response('data: hello\n\n', { status: 200, headers: { 'Content-Type': 'text/event-stream' } })
    const fetchMock = server(stream)
    const signal = new AbortController().signal

    const response = await openStream('/live', signal)

    expect(response).toBe(stream)
    expect(fetchMock).toHaveBeenCalledWith(url('/live'), { ...getRequest(bearer(FRESH.token)), signal })
  })

  it('given a stream with a token about to expire when it opens then refreshes it first', async () => {
    setTokens(EXPIRED)
    const fetchMock = server(jsonResponse(200, RENEWED), new Response('', { status: 200 }))
    const signal = new AbortController().signal

    await openStream('/live', signal)

    expect(fetchMock).toHaveBeenNthCalledWith(1, REFRESH_URL, REFRESH_REQUEST)
    expect(fetchMock).toHaveBeenNthCalledWith(2, url('/live'), { ...getRequest(bearer(RENEWED.token)), signal })
  })

  it('given a stream the api rejects when the refresh works then opens it again with the new token', async () => {
    setTokens(FRESH)
    const stream = new Response('', { status: 200 })
    const fetchMock = server(new Response(null, { status: 401 }), jsonResponse(200, RENEWED), stream)
    const signal = new AbortController().signal

    const response = await openStream('/live', signal)

    expect(response).toBe(stream)
    expect(fetchMock).toHaveBeenNthCalledWith(3, url('/live'), { ...getRequest(bearer(RENEWED.token)), signal })
  })

  it('given a stream the api rejects when the refresh is refused then throws the 401', async () => {
    setTokens(FRESH)
    server(new Response(null, { status: 401 }), jsonResponse(401, INVALID_REFRESH))

    const opening = openStream('/live', new AbortController().signal)

    await expect(opening).rejects.toMatchObject({ status: 401, code: 'Http.401' })
    expect(getTokens()).toBeNull()
  })

  it('given a suspended account when a stream opens then logs out and throws', async () => {
    setTokens(FRESH)
    const fetchMock = server(jsonResponse(401, { code: 'Auth.AccountSuspended', message: 'Suspended.' }))

    const opening = openStream('/live', new AbortController().signal)

    await expect(opening).rejects.toMatchObject({ status: 401, code: 'Auth.AccountSuspended' })
    expect(getTokens()).toBeNull()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('given a visitor when a stream gets 401 then throws without a refresh', async () => {
    const fetchMock = server(new Response(null, { status: 401 }))

    const opening = openStream('/live', new AbortController().signal)

    await expect(opening).rejects.toMatchObject({ status: 401, code: 'Http.401' })
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('given another tab logs in when the storage event fires then the client refreshes the tokens', async () => {
    const fetchMock = server(jsonResponse(200, RENEWED))
    localStorage.setItem(SESSION_KEY, `${Date.now()}-${Math.random()}`)

    window.dispatchEvent(new StorageEvent('storage', { key: SESSION_KEY, newValue: 'new-marker' }))

    // The onLoginInAnotherTab listener in client.ts calls refreshTokens() asynchronously; wait for it.
    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1))
    expect(fetchMock).toHaveBeenCalledWith(REFRESH_URL, REFRESH_REQUEST)
  })
})
