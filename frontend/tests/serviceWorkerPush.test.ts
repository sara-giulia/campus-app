// The push handlers of public/sw.js, run in a fake service worker scope.
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { mock, test } from 'node:test'
import { runInNewContext } from 'node:vm'

const ORIGIN = 'https://market.example'
const SOURCE = readFileSync(new URL('../public/sw.js', import.meta.url), 'utf8')

function load(openUrls: string[] = []) {
  const listeners: Record<string, (event: object) => void> = {}
  const windows = openUrls.map((url) => ({ url, focus: mock.fn(async () => {}) }))
  const showNotification = mock.fn(async (_title: string, _options: object) => {})
  const openWindow = mock.fn(async (_url: string) => {})
  const self = {
    location: { origin: ORIGIN },
    addEventListener: (type: string, listener: (event: object) => void) => (listeners[type] = listener),
    registration: { showNotification },
    clients: { matchAll: async () => windows, openWindow },
  }
  runInNewContext(SOURCE, { self, URL })

  async function dispatch(type: string, event: object) {
    let done: Promise<unknown> = Promise.resolve()
    listeners[type]!({ ...event, waitUntil: (promise: Promise<unknown>) => (done = promise) })
    await done
  }
  const click = (url?: string) => dispatch('notificationclick', { notification: { close() {}, data: { url } } })

  return { dispatch, click, windows, showNotification, openWindow }
}

test('shows the title, body and url of the payload', async () => {
  const worker = load()

  await worker.dispatch('push', { data: { json: () => ({ title: 'T', body: 'B', url: '/messages/1' }) } })

  const [title, options] = worker.showNotification.mock.calls[0]!.arguments
  assert.equal(title, 'T')
  assert.equal(JSON.stringify(options), JSON.stringify({ body: 'B', icon: '/icons/icon-192.png', data: { url: '/messages/1' } }))
})

test('still shows a notification without a readable payload', async () => {
  const worker = load()

  await worker.dispatch('push', { data: null })
  await worker.dispatch('push', { data: { json: () => JSON.parse('not json') } })

  assert.deepEqual(
    worker.showNotification.mock.calls.map((call) => call.arguments[0]),
    ['CampusMarket', 'CampusMarket'],
  )
})

test('focuses the tab that already shows the page', async () => {
  const worker = load([`${ORIGIN}/messages/1`])

  await worker.click('/messages/1')

  assert.equal(worker.windows[0]!.focus.mock.callCount(), 1)
  assert.equal(worker.openWindow.mock.callCount(), 0)
})

test('opens a page that is not shown yet, and never another site', async () => {
  const worker = load([`${ORIGIN}/`])

  await worker.click('/messages/2')
  await worker.click('https://evil.example/x')
  await worker.click()

  assert.deepEqual(
    worker.openWindow.mock.calls.map((call) => call.arguments[0]),
    [`${ORIGIN}/messages/2`],
  )
  assert.equal(worker.windows[0]!.focus.mock.callCount(), 2)
})
