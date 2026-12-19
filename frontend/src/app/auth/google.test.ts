import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

const SCRIPT_URL = 'https://accounts.google.com/gsi/client'

type GoogleIdApi = import('./google').GoogleIdApi
type GoogleWindow = Window & { google?: { accounts?: { id?: GoogleIdApi } } }

function fakeApi(): GoogleIdApi {
  return {
    initialize: vi.fn(),
    renderButton: vi.fn(),
    cancel: vi.fn(),
  }
}

function makeToken(payload: Record<string, unknown> | string): string {
  const header = btoa('{}')
  const body =
    typeof payload === 'string'
      ? btoa(payload).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_')
      : btoa(JSON.stringify(payload)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_')
  return `${header}.${body}.sig`
}

// Each test gets a fresh module so the internal `loader` cache does not leak between tests.
async function freshLoad() {
  vi.resetModules()
  const module = await import('./google')
  return module
}

describe('loadGoogleIdentity', () => {
  beforeEach(() => {
    document.head.querySelectorAll(`script[src="${SCRIPT_URL}"]`).forEach((script) => script.remove())
    delete (window as GoogleWindow).google
  })

  afterEach(() => {
    document.head.querySelectorAll(`script[src="${SCRIPT_URL}"]`).forEach((script) => script.remove())
    delete (window as GoogleWindow).google
  })

  it('given no script yet when called then appends the Google script and resolves with its id API', async () => {
    const { loadGoogleIdentity } = await freshLoad()
    const api = fakeApi()

    const pending = loadGoogleIdentity()
    const script = document.head.querySelector<HTMLScriptElement>(`script[src="${SCRIPT_URL}"]`)!
    ;(window as GoogleWindow).google = { accounts: { id: api } }

    script.dispatchEvent(new Event('load'))
    await expect(pending).resolves.toBe(api)
    expect(script.async).toBe(true)
    expect(script.defer).toBe(true)
  })

  it('given the script already exists when called then attaches to it without adding a new one', async () => {
    const { loadGoogleIdentity } = await freshLoad()
    const api = fakeApi()
    const existing = document.createElement('script')
    existing.src = SCRIPT_URL
    document.head.appendChild(existing)

    const pending = loadGoogleIdentity()
    ;(window as GoogleWindow).google = { accounts: { id: api } }
    existing.dispatchEvent(new Event('load'))

    await expect(pending).resolves.toBe(api)
    expect(document.head.querySelectorAll(`script[src="${SCRIPT_URL}"]`)).toHaveLength(1)
  })

  it('given the loader is called twice when the script loads then returns the same promise', async () => {
    const { loadGoogleIdentity } = await freshLoad()
    const api = fakeApi()

    const first = loadGoogleIdentity()
    const second = loadGoogleIdentity()
    const script = document.head.querySelector<HTMLScriptElement>(`script[src="${SCRIPT_URL}"]`)!
    ;(window as GoogleWindow).google = { accounts: { id: api } }
    script.dispatchEvent(new Event('load'))

    await expect(first).resolves.toBe(api)
    await expect(second).resolves.toBe(api)
    expect(document.head.querySelectorAll(`script[src="${SCRIPT_URL}"]`)).toHaveLength(1)
  })

  it('given the script loads but the id API is missing when it fires load then rejects', async () => {
    const { loadGoogleIdentity } = await freshLoad()

    const pending = loadGoogleIdentity()
    const script = document.head.querySelector<HTMLScriptElement>(`script[src="${SCRIPT_URL}"]`)!
    script.dispatchEvent(new Event('load'))

    await expect(pending).rejects.toThrow('Google Identity Services loaded without the expected id API.')
  })

  it('given the script errors when it fires error then rejects and lets the next call retry', async () => {
    const { loadGoogleIdentity } = await freshLoad()

    const pending = loadGoogleIdentity()
    const script = document.head.querySelector<HTMLScriptElement>(`script[src="${SCRIPT_URL}"]`)!
    script.dispatchEvent(new Event('error'))
    await expect(pending).rejects.toThrow('Failed to load Google Identity Services.')
    await Promise.resolve()

    const api = fakeApi()
    document.head.querySelectorAll(`script[src="${SCRIPT_URL}"]`).forEach((s) => s.remove())
    const second = loadGoogleIdentity()
    const retried = document.head.querySelector<HTMLScriptElement>(`script[src="${SCRIPT_URL}"]`)!
    ;(window as GoogleWindow).google = { accounts: { id: api } }
    retried.dispatchEvent(new Event('load'))

    await expect(second).resolves.toBe(api)
  })
})

describe('readEmailFromIdToken', () => {
  it('given a token with an email claim when read then returns the email', async () => {
    const { readEmailFromIdToken } = await freshLoad()
    const token = makeToken({ email: 'ana@example.com' })

    expect(readEmailFromIdToken(token)).toBe('ana@example.com')
  })

  it('given a token with no email when read then returns null', async () => {
    const { readEmailFromIdToken } = await freshLoad()
    const token = makeToken({ sub: 'x' })

    expect(readEmailFromIdToken(token)).toBeNull()
  })

  it('given a token without a payload segment when read then returns null', async () => {
    const { readEmailFromIdToken } = await freshLoad()

    expect(readEmailFromIdToken('only-header')).toBeNull()
  })

  it('given a token with an invalid payload when read then returns null', async () => {
    const { readEmailFromIdToken } = await freshLoad()

    expect(readEmailFromIdToken(makeToken('not json'))).toBeNull()
  })

  it('given a token with a non-string email when read then returns null', async () => {
    const { readEmailFromIdToken } = await freshLoad()
    const token = makeToken({ email: 42 })

    expect(readEmailFromIdToken(token)).toBeNull()
  })
})
