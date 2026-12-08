// The Web Push logic of the browser, apart from React and from the API client, so it can be unit tested
// (tests/pushSubscription.test.ts). The backend calls are passed in (backend.ts has the real ones).

export interface PushKeys {
  endpoint: string
  p256dh: string
  auth: string
}

export interface PushBackend {
  publicKey(): Promise<string>
  save(subscription: PushKeys): Promise<unknown>
  remove(endpoint: string): Promise<unknown>
}

// 'unsupported': the browser has no Web Push (or no service worker is registered, as in development).
// 'unavailable': the server has no push keys, or did not answer.
export type PushState = 'unsupported' | 'unavailable' | 'denied' | 'off' | 'on'

export function isPushSupported(): boolean {
  return 'serviceWorker' in navigator && 'PushManager' in globalThis && 'Notification' in globalThis
}

// The VAPID public key comes as base64url; subscribe() wants bytes.
export function decodeBase64Url(value: string): Uint8Array<ArrayBuffer> {
  const base64 = value.replace(/-/g, '+').replace(/_/g, '/')
  const text = atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '='))
  return Uint8Array.from(text, (character) => character.charCodeAt(0))
}

export function toPushKeys(subscription: PushSubscription): PushKeys {
  const { endpoint, keys } = subscription.toJSON()
  if (!endpoint || !keys?.p256dh || !keys.auth) throw new Error('The browser gave an incomplete push subscription.')
  return { endpoint, p256dh: keys.p256dh, auth: keys.auth }
}

// getRegistration, not .ready: .ready never resolves when no service worker is registered.
async function pushManager(): Promise<PushManager | null> {
  if (!isPushSupported()) return null
  const registration = await navigator.serviceWorker.getRegistration()
  return registration?.pushManager ?? null
}

// Only reads: it never asks for permission.
export async function readPushState(backend: PushBackend): Promise<PushState> {
  const manager = await pushManager()
  if (!manager) return 'unsupported'
  if (Notification.permission === 'denied') return 'denied'
  if (Notification.permission === 'granted' && (await manager.getSubscription())) return 'on'
  try {
    await backend.publicKey()
    return 'off'
  } catch {
    return 'unavailable'
  }
}

// Call it from a click: browsers only show the permission question after a user gesture.
export async function enablePush(backend: PushBackend): Promise<PushState> {
  const manager = await pushManager()
  if (!manager) return 'unsupported'

  const permission = await Notification.requestPermission()
  if (permission !== 'granted') return permission === 'denied' ? 'denied' : 'off'

  const applicationServerKey = decodeBase64Url(await backend.publicKey())
  // An older subscription may use another server key, and subscribe() would then fail.
  await (await manager.getSubscription())?.unsubscribe()
  const subscription = await manager.subscribe({ userVisibleOnly: true, applicationServerKey })
  try {
    await backend.save(toPushKeys(subscription))
  } catch (error) {
    // The server does not know it, so the browser must not look subscribed.
    await subscription.unsubscribe()
    throw error
  }
  return 'on'
}

export async function disablePush(backend: PushBackend): Promise<PushState> {
  const manager = await pushManager()
  if (!manager) return 'unsupported'
  const subscription = await manager.getSubscription()
  if (!subscription) return 'off'

  // The browser first: even if the server call fails, nothing arrives any more, and the server
  // deletes the subscription at its next send (the push service answers 410).
  await subscription.unsubscribe()
  await backend.remove(subscription.endpoint)
  return 'off'
}
