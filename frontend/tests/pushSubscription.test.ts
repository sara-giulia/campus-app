// Run with `npm test` (the test runner built into Node, no extra packages).
import assert from 'node:assert/strict'
import { afterEach, beforeEach, mock, test } from 'node:test'
import {
  decodeBase64Url,
  disablePush,
  enablePush,
  readPushState,
  toPushKeys,
  type PushBackend,
} from '../src/push/subscription.ts'

const KEYS = { endpoint: 'https://push.example.com/a', p256dh: 'p', auth: 'a' }
const GLOBALS = ['PushManager', 'Notification']

function setGlobal(name: string, value: unknown) {
  Object.defineProperty(globalThis, name, { configurable: true, value })
}

function fakeSubscription(json: object = { endpoint: KEYS.endpoint, keys: { p256dh: 'p', auth: 'a' } }) {
  return { endpoint: KEYS.endpoint, toJSON: () => json, unsubscribe: mock.fn(async () => true) }
}

// A browser with Web Push: `existing` is what it is already subscribed with.
function useBrowser({ permission = 'default', answer = 'granted', existing = null as object | null } = {}) {
  const created = fakeSubscription()
  const manager = {
    getSubscription: mock.fn(async () => existing),
    subscribe: mock.fn(async (_options: object) => created),
  }
  const requestPermission = mock.fn(async () => answer)
  setGlobal('PushManager', {})
  setGlobal('Notification', { permission, requestPermission })
  setGlobal('navigator', { serviceWorker: { getRegistration: async () => ({ pushManager: manager }) } })
  return { manager, created, requestPermission }
}

let backend: PushBackend & { save: ReturnType<typeof mock.fn>; remove: ReturnType<typeof mock.fn> }

beforeEach(() => {
  backend = {
    publicKey: async () => 'AQID',
    save: mock.fn(async () => {}),
    remove: mock.fn(async () => {}),
  }
})

afterEach(() => {
  for (const name of GLOBALS) Reflect.deleteProperty(globalThis, name)
})

const noPush: [string, object][] = [
  ['has no service workers', {}],
  ['has no registered service worker', { serviceWorker: { getRegistration: async () => undefined } }],
]

for (const [name, navigatorValue] of noPush) {
  test(`is unsupported when the browser ${name}`, async () => {
    setGlobal('PushManager', {})
    setGlobal('Notification', {})
    setGlobal('navigator', navigatorValue)

    assert.equal(await readPushState(backend), 'unsupported')
    assert.equal(await enablePush(backend), 'unsupported')
    assert.equal(await disablePush(backend), 'unsupported')
  })
}

test('reads denied, on and off without asking for permission', async () => {
  useBrowser({ permission: 'denied' })
  assert.equal(await readPushState(backend), 'denied')

  useBrowser({ permission: 'granted', existing: fakeSubscription() })
  assert.equal(await readPushState(backend), 'on')

  const { requestPermission } = useBrowser({ permission: 'granted' })
  assert.equal(await readPushState(backend), 'off')
  assert.equal(requestPermission.mock.callCount(), 0)
})

test('is unavailable when the server gives no public key', async () => {
  useBrowser()
  backend.publicKey = async () => Promise.reject(new Error('503'))

  assert.equal(await readPushState(backend), 'unavailable')
})

test('subscribes with the server key and saves the subscription', async () => {
  const old = fakeSubscription()
  const { manager } = useBrowser({ existing: old })

  assert.equal(await enablePush(backend), 'on')

  assert.equal(old.unsubscribe.mock.callCount(), 1)
  assert.deepEqual(manager.subscribe.mock.calls[0]!.arguments, [
    { userVisibleOnly: true, applicationServerKey: new Uint8Array([1, 2, 3]) },
  ])
  assert.deepEqual(backend.save.mock.calls[0]!.arguments, [KEYS])
})

for (const [answer, state] of [['denied', 'denied'], ['default', 'off']]) {
  test(`does not subscribe when the permission answer is ${answer}`, async () => {
    const { manager } = useBrowser({ answer })

    assert.equal(await enablePush(backend), state)
    assert.equal(manager.subscribe.mock.callCount(), 0)
  })
}

test('undoes the browser subscription when the server refuses it', async () => {
  const { created } = useBrowser()
  backend.save = mock.fn(async () => Promise.reject(new Error('400')))

  await assert.rejects(enablePush(backend), /400/)
  assert.equal(created.unsubscribe.mock.callCount(), 1)
})

test('unsubscribes the browser and tells the server', async () => {
  const existing = fakeSubscription()
  useBrowser({ existing })

  assert.equal(await disablePush(backend), 'off')

  assert.equal(existing.unsubscribe.mock.callCount(), 1)
  assert.deepEqual(backend.remove.mock.calls[0]!.arguments, [KEYS.endpoint])
})

test('has nothing to disable without a subscription', async () => {
  useBrowser()

  assert.equal(await disablePush(backend), 'off')
  assert.equal(backend.remove.mock.callCount(), 0)
})

test('decodes base64url without padding', () => {
  assert.deepEqual(decodeBase64Url('-_8'), new Uint8Array([251, 255]))
})

test('refuses an incomplete subscription', () => {
  for (const json of [{}, { endpoint: 'e' }, { endpoint: 'e', keys: { auth: 'a' } }, { endpoint: 'e', keys: { p256dh: 'p' } }]) {
    assert.throws(() => toPushKeys(fakeSubscription(json) as unknown as PushSubscription), /incomplete/)
  }
})
