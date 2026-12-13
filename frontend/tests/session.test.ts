// The session handling of src/api (tokens.ts, session.ts, client.ts, auth.ts) with a fake browser.
import assert from 'node:assert/strict'
import { registerHooks } from 'node:module'
import { beforeEach, test } from 'node:test'

// src/ imports without extensions (Vite resolves them), and config.ts reads import.meta.env.
registerHooks({
  resolve(specifier, context, nextResolve) {
    if (specifier === './config') {
      const stub = 'export const API_URL = ""; export const API_PREFIX = "/api/v1"'
      return { url: `data:text/javascript,${encodeURIComponent(stub)}`, shortCircuit: true }
    }
    const extensionless = specifier.startsWith('.') && !/\.\w+$/.test(specifier)
    return nextResolve(extensionless ? `${specifier}.ts` : specifier, context)
  },
})

const storage = new Map<string, string>([['campusmarket.tokens', '{"refreshToken":"old"}']])
let onStorage: (event: { key: string | null }) => void = () => {}
Object.defineProperty(globalThis, 'localStorage', {
  configurable: true,
  value: {
    getItem: (key: string) => storage.get(key) ?? null,
    setItem: (key: string, value: string) => void storage.set(key, value),
    removeItem: (key: string) => void storage.delete(key),
  },
})
Object.defineProperty(globalThis, 'window', {
  configurable: true,
  value: { addEventListener: (_type: string, listener: typeof onStorage) => (onStorage = listener) },
})

// Not literal paths: the e2e tsconfig (nodenext) must not type-check src/, which the app tsconfig does.
const load = (path: string) => import(new URL(path, import.meta.url).href)
const tokens = await load('../src/api/tokens.ts')
const client = await load('../src/api/client.ts')
const auth = await load('../src/api/auth.ts')

const FRESH = () => ({ token: 'access-1', expiresAt: new Date(Date.now() + 900_000).toISOString() })

interface Call {
  url: string
  init: RequestInit & { headers: Record<string, string> }
}
let calls: Call[] = []
function useApi(answer: (url: string) => Response) {
  calls = []
  globalThis.fetch = (async (url: string, init: Call['init']) => {
    calls.push({ url, init })
    return answer(url)
  }) as typeof fetch
}
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const urls = () => calls.map((call) => call.url)

beforeEach(() => tokens.setTokens(null))

test('the tokens of older versions are removed from localStorage on startup', () => {
  assert.equal(storage.has('campusmarket.tokens'), false)
})

test('a login keeps the access token in memory and no token in localStorage', () => {
  tokens.startSession({ ...FRESH(), refreshToken: 'secret' })

  assert.deepEqual(Object.keys(tokens.getTokens()), ['token', 'expiresAt'])
  assert.equal(tokens.hasSession(), true)
  assert.doesNotMatch([...storage.values()].join(), /access-1|secret/)
})

test('requests at the same time, without an access token, share one refresh that sends the cookie', async () => {
  tokens.startSession(FRESH())
  onStorage({ key: 'something-else' })
  // As after a page load: the marker is there, the memory is empty.
  tokens.setTokens(null)
  storage.set(tokens.SESSION_KEY, '1')
  useApi((url) => (url.endsWith('/auth/refresh') ? json(FRESH()) : json({})))

  await Promise.all([client.api.get('/a'), client.api.get('/b')])

  assert.deepEqual(urls(), ['/api/v1/auth/refresh', '/api/v1/a', '/api/v1/b'])
  assert.equal(calls[0]!.init.headers['X-CampusMarket-Auth'], '1')
  assert.equal(calls[0]!.init.credentials, 'same-origin')
  assert.equal(calls[0]!.init.body, undefined)
  assert.equal(calls[1]!.init.headers.Authorization, 'Bearer access-1')
})

test('without a session nothing is refreshed', async () => {
  useApi(() => json({}))

  await client.api.get('/a')

  assert.equal(await client.refreshTokens(), false)
  assert.deepEqual(urls(), ['/api/v1/a'])
})

test('a refused refresh logs out', async () => {
  tokens.startSession(FRESH())
  useApi(() => json({ code: 'Auth.InvalidRefreshToken' }, 401))

  assert.equal(await client.refreshTokens(), false)

  assert.equal(tokens.getTokens(), null)
  assert.equal(tokens.hasSession(), false)
})

test('a network error during the refresh keeps the session', async () => {
  tokens.startSession(FRESH())
  globalThis.fetch = (async () => {
    throw new TypeError('offline')
  }) as typeof fetch

  assert.equal(await client.refreshTokens(), false)

  assert.equal(tokens.hasSession(), true)
})

test('logout calls the API without a body and forgets the session, also when the API refuses', async () => {
  tokens.startSession(FRESH())
  useApi((url) => (url.endsWith('/auth/logout') ? json({}, 401) : json({})))

  await auth.logout()

  const logout = calls.find((call) => call.url === '/api/v1/auth/logout')
  assert.equal(logout?.init.body, undefined)
  assert.equal(logout?.init.headers['X-CampusMarket-Auth'], '1')
  assert.equal(tokens.hasSession(), false)
})

test('without Web Locks the task still runs', async () => {
  const { withSessionLock } = await load('../src/api/session.ts')
  const original = Object.getOwnPropertyDescriptor(globalThis, 'navigator')!
  Object.defineProperty(globalThis, 'navigator', { configurable: true, value: undefined })
  try {
    assert.equal(await withSessionLock(async () => 'done'), 'done')
  } finally {
    Object.defineProperty(globalThis, 'navigator', original)
  }
})

test('logout and login in another tab are followed', () => {
  const seen: unknown[] = []
  let logins = 0
  const stop = tokens.onTokensChange((value: unknown) => seen.push(value))
  const stopLogins = tokens.onLoginInAnotherTab(() => logins++)
  tokens.setTokens(FRESH())

  storage.set(tokens.SESSION_KEY, 'other-login')
  useApi(() => json(FRESH()))
  onStorage({ key: tokens.SESSION_KEY })
  assert.equal(logins, 1)

  storage.delete(tokens.SESSION_KEY)
  onStorage({ key: null })
  assert.equal(tokens.getTokens(), null)
  assert.equal(seen.at(-1), null)
  stop()
  stopLogins()
})
