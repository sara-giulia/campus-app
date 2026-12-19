import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { decodeBase64Url, disablePush, enablePush, isPushSupported, readPushState, toPushKeys, type PushBackend, type PushKeys } from './subscription'

type Permission = 'default' | 'granted' | 'denied'

interface FakeSubscription {
  endpoint: string
  toJSON(): { endpoint: string; keys: { p256dh: string; auth: string } }
  unsubscribe: ReturnType<typeof vi.fn>
}

interface FakeManager {
  getSubscription: ReturnType<typeof vi.fn>
  subscribe: ReturnType<typeof vi.fn>
}

function makeSubscription(endpoint = 'https://push/1'): FakeSubscription {
  return {
    endpoint,
    toJSON: () => ({ endpoint, keys: { p256dh: 'p', auth: 'a' } }),
    unsubscribe: vi.fn().mockResolvedValue(undefined),
  }
}

function fakeBackend(): PushBackend {
  return {
    publicKey: vi.fn().mockResolvedValue('AAAA'),
    save: vi.fn().mockResolvedValue(undefined),
    remove: vi.fn().mockResolvedValue(undefined),
  }
}

function installBrowser(
  options: {
    permission?: Permission
    manager?: FakeManager | null
    requestPermission?: Permission
    hasRegistration?: boolean
    hasPushManager?: boolean
  } = {},
): void {
  const {
    permission = 'default',
    manager = { getSubscription: vi.fn(), subscribe: vi.fn() },
    requestPermission = permission,
    hasRegistration = true,
    hasPushManager = true,
  } = options
  const Notification = Object.assign(
    class {
      static permission: Permission = permission
      static requestPermission = vi.fn().mockResolvedValue(requestPermission)
    },
  )
  vi.stubGlobal('Notification', Notification)
  if (hasPushManager) vi.stubGlobal('PushManager', class {})
  const serviceWorker = {
    getRegistration: vi.fn().mockResolvedValue(hasRegistration ? { pushManager: manager } : null),
  }
  Object.defineProperty(navigator, 'serviceWorker', { value: serviceWorker, configurable: true })
}

afterEach(() => {
  vi.unstubAllGlobals()
  Reflect.deleteProperty(navigator, 'serviceWorker')
})

describe('isPushSupported', () => {
  it('given serviceWorker PushManager and Notification are present when checked then returns true', () => {
    installBrowser()

    expect(isPushSupported()).toBe(true)
  })

  it('given PushManager is missing when checked then returns false', () => {
    Object.defineProperty(navigator, 'serviceWorker', { value: {}, configurable: true })

    expect(isPushSupported()).toBe(false)
  })
})

describe('decodeBase64Url', () => {
  it('given a base64url value when decoded then returns the byte array', () => {
    const bytes = decodeBase64Url('aGVsbG8')

    expect(Array.from(bytes)).toEqual([104, 101, 108, 108, 111])
  })
})

describe('toPushKeys', () => {
  it('given a complete subscription when called then returns the keys and endpoint', () => {
    const sub = makeSubscription('https://e')

    expect(toPushKeys(sub as unknown as PushSubscription)).toEqual({ endpoint: 'https://e', p256dh: 'p', auth: 'a' })
  })

  it('given a subscription missing keys when called then throws', () => {
    const bad = { endpoint: '', toJSON: () => ({ endpoint: '', keys: { p256dh: '', auth: '' } }) }

    expect(() => toPushKeys(bad as unknown as PushSubscription)).toThrow(/incomplete/)
  })
})

describe('readPushState', () => {
  it('given push is not supported when called then returns unsupported', async () => {
    Object.defineProperty(navigator, 'serviceWorker', { value: {}, configurable: true })

    expect(await readPushState(fakeBackend())).toBe('unsupported')
  })

  it('given no service worker registration when called then returns unsupported', async () => {
    installBrowser({ hasRegistration: false })

    expect(await readPushState(fakeBackend())).toBe('unsupported')
  })

  it('given permission is denied when called then returns denied', async () => {
    installBrowser({ permission: 'denied' })

    expect(await readPushState(fakeBackend())).toBe('denied')
  })

  it('given permission is granted and there is a subscription when called then returns on', async () => {
    const manager = { getSubscription: vi.fn().mockResolvedValue(makeSubscription()), subscribe: vi.fn() }
    installBrowser({ permission: 'granted', manager })

    expect(await readPushState(fakeBackend())).toBe('on')
  })

  it('given permission is granted with no subscription when called then returns off (via publicKey ok)', async () => {
    const manager = { getSubscription: vi.fn().mockResolvedValue(null), subscribe: vi.fn() }
    installBrowser({ permission: 'granted', manager })

    expect(await readPushState(fakeBackend())).toBe('off')
  })

  it('given publicKey fails when called then returns unavailable', async () => {
    installBrowser()
    const backend = fakeBackend()
    backend.publicKey = vi.fn().mockRejectedValue(new Error('server'))

    expect(await readPushState(backend)).toBe('unavailable')
  })
})

describe('enablePush', () => {
  beforeEach(() => {
    vi.stubGlobal('atob', (input: string) => Buffer.from(input, 'base64').toString('binary'))
  })

  it('given push is not supported when called then returns unsupported', async () => {
    Object.defineProperty(navigator, 'serviceWorker', { value: {}, configurable: true })

    expect(await enablePush(fakeBackend())).toBe('unsupported')
  })

  it('given permission is denied when the request answers denied then returns denied', async () => {
    installBrowser({ requestPermission: 'denied' })

    expect(await enablePush(fakeBackend())).toBe('denied')
  })

  it('given permission is default when the request answers default then returns off', async () => {
    installBrowser({ requestPermission: 'default' })

    expect(await enablePush(fakeBackend())).toBe('off')
  })

  it('given permission is granted when subscribing succeeds then saves the subscription and returns on', async () => {
    const subscription = { ...makeSubscription(), unsubscribe: vi.fn() }
    const manager = { getSubscription: vi.fn().mockResolvedValue(null), subscribe: vi.fn().mockResolvedValue(subscription) }
    installBrowser({ requestPermission: 'granted', manager })
    const backend = fakeBackend()

    expect(await enablePush(backend)).toBe('on')
    expect(backend.save).toHaveBeenCalled()
  })

  it('given there was an older subscription when subscribing again then unsubscribes the old one first', async () => {
    const old = makeSubscription('https://old')
    const fresh = makeSubscription('https://new')
    const manager = {
      getSubscription: vi.fn().mockResolvedValueOnce(old),
      subscribe: vi.fn().mockResolvedValue(fresh),
    }
    installBrowser({ requestPermission: 'granted', manager })

    await enablePush(fakeBackend())

    expect(old.unsubscribe).toHaveBeenCalled()
  })

  it('given save fails when subscribing then unsubscribes and rethrows', async () => {
    const subscription = makeSubscription()
    const manager = { getSubscription: vi.fn().mockResolvedValue(null), subscribe: vi.fn().mockResolvedValue(subscription) }
    installBrowser({ requestPermission: 'granted', manager })
    const backend = fakeBackend()
    backend.save = vi.fn().mockRejectedValue(new Error('server'))

    await expect(enablePush(backend)).rejects.toThrow('server')
    expect(subscription.unsubscribe).toHaveBeenCalled()
  })
})

describe('disablePush', () => {
  it('given push is not supported when called then returns unsupported', async () => {
    Object.defineProperty(navigator, 'serviceWorker', { value: {}, configurable: true })

    expect(await disablePush(fakeBackend())).toBe('unsupported')
  })

  it('given no subscription when called then returns off', async () => {
    const manager = { getSubscription: vi.fn().mockResolvedValue(null), subscribe: vi.fn() }
    installBrowser({ manager })

    expect(await disablePush(fakeBackend())).toBe('off')
  })

  it('given a subscription when called then unsubscribes and tells the backend', async () => {
    const sub = makeSubscription()
    const manager = { getSubscription: vi.fn().mockResolvedValue(sub), subscribe: vi.fn() }
    installBrowser({ manager })
    const backend = fakeBackend()

    expect(await disablePush(backend)).toBe('off')
    expect(sub.unsubscribe).toHaveBeenCalled()
    expect(backend.remove).toHaveBeenCalledWith(sub.endpoint)
  })
})
