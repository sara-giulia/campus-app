// Run with `npm test` (the test runner built into Node, no extra packages).
import assert from 'node:assert/strict'
import { afterEach, beforeEach, mock, test } from 'node:test'
import { registerServiceWorker } from '../src/pwa/registerServiceWorker.ts'

let page: EventTarget

beforeEach(() => {
  page = new EventTarget()
  Object.defineProperty(globalThis, 'window', { configurable: true, value: page })
})

afterEach(() => {
  mock.restoreAll()
  Reflect.deleteProperty(globalThis, 'window')
})

function useNavigator(value: object) {
  Object.defineProperty(globalThis, 'navigator', { configurable: true, value })
}

function useServiceWorker(result: Promise<unknown>) {
  const register = mock.fn((_url: string) => result)
  useNavigator({ serviceWorker: { register } })
  return register
}

test('registers /sw.js only after the window has loaded', () => {
  const register = useServiceWorker(Promise.resolve())

  registerServiceWorker(true)
  assert.equal(register.mock.callCount(), 0)

  page.dispatchEvent(new Event('load'))
  assert.deepEqual(register.mock.calls[0]!.arguments, ['/sw.js'])
})

test('does nothing outside production', () => {
  const register = useServiceWorker(Promise.resolve())

  registerServiceWorker(false)
  page.dispatchEvent(new Event('load'))

  assert.equal(register.mock.callCount(), 0)
})

test('does nothing when the browser has no service workers', () => {
  useNavigator({})
  const listen = mock.method(page, 'addEventListener')

  registerServiceWorker(true)

  assert.equal(listen.mock.callCount(), 0)
})

test('catches and logs a failed registration', async () => {
  const error = new Error('blocked')
  useServiceWorker(Promise.reject(error))
  const warn = mock.method(console, 'warn', () => {})

  registerServiceWorker(true)
  page.dispatchEvent(new Event('load'))
  await new Promise((resolve) => setImmediate(resolve))

  assert.deepEqual(warn.mock.calls[0]!.arguments, ['Service worker registration failed', error])
})
