// CampusMarket service worker (hand-written, served as is from /sw.js).
// Raise CACHE_VERSION when this file, offline.html or an unhashed public file changes:
// activate then deletes the old caches.

const CACHE_PREFIX = 'campusmarket-'
const CACHE_VERSION = 'v3'
const CACHE_NAME = CACHE_PREFIX + CACHE_VERSION
const API_CACHE_NAME = CACHE_PREFIX + 'api-' + CACHE_VERSION
const OFFLINE_URL = '/offline.html'
const STATIC_FILE = /\.(?:js|css|png|jpe?g|svg|webp|avif|gif|ico|woff2?|ttf)$/i
// Browse/view listings offline: GET /api/listings and GET /api/listings/{id} are the only writes-free
// read endpoints we cache. Everything else under /api stays network-only (writes, auth, messaging, admin).
const CACHEABLE_API = /^\/api\/listings(?:\/[^/]+)?$/i

// ---- Lifecycle ----

async function precache() {
  const cache = await caches.open(CACHE_NAME)
  // 'reload' skips the HTTP cache, so a new version never stores an old offline page.
  await cache.add(new Request(OFFLINE_URL, { cache: 'reload' }))
  await self.skipWaiting()
}

async function deleteOldCaches() {
  const names = await caches.keys()
  const kept = new Set([CACHE_NAME, API_CACHE_NAME])
  const old = names.filter((name) => name.startsWith(CACHE_PREFIX) && !kept.has(name))
  await Promise.all(old.map((name) => caches.delete(name)))
  await self.clients.claim()
}

// Stale-while-revalidate: answer from cache if there, kick off a background refresh in any case.
// On a cold cache, wait for the network so the first request still gets fresh data (or fails).
async function staleWhileRevalidate(event) {
  const cache = await caches.open(API_CACHE_NAME)
  const cached = await cache.match(event.request)
  const networkPromise = fetch(event.request)
    .then((response) => {
      if (response.status === 200) {
        cache.put(event.request, response.clone()).catch(() => {})
      }
      return response
    })
    .catch(() => cached ?? Response.error())

  if (cached) {
    event.waitUntil(networkPromise.catch(() => {}))
    return cached
  }
  return networkPromise
}

self.addEventListener('install', (event) => event.waitUntil(precache()))
self.addEventListener('activate', (event) => event.waitUntil(deleteOldCaches()))

// ---- Fetching ----

// Pages always come from the network; the offline page only when the network fails.
async function networkFirst(request) {
  try {
    return await fetch(request)
  } catch {
    const offline = await caches.match(OFFLINE_URL)
    return offline ?? Response.error()
  }
}

async function cacheFirst(event) {
  const cache = await caches.open(CACHE_NAME)
  const cached = await cache.match(event.request)
  if (cached) return cached

  const response = await fetch(event.request)
  // Never keep errors, or the SPA's index.html answered in place of a missing file.
  const isHtml = response.headers.get('content-type')?.includes('text/html')
  if (response.status === 200 && !isHtml) {
    // A failed write (storage full) must not fail the request.
    event.waitUntil(cache.put(event.request, response.clone()).catch(() => {}))
  }
  return response
}

self.addEventListener('fetch', (event) => {
  const { request } = event
  const url = new URL(request.url)

  // Left to the browser: writes and other origins (fonts are bundled, map tiles are not ours).
  if (request.method !== 'GET' || url.origin !== self.location.origin) return

  const path = url.pathname.toLowerCase()

  // Listings (list + detail) use stale-while-revalidate so the last view stays readable offline.
  // Every other /api path stays network-only (writes, auth, messaging, admin, ML endpoints).
  if (path === '/api' || path.startsWith('/api/')) {
    if (CACHEABLE_API.test(path)) event.respondWith(staleWhileRevalidate(event))
    return
  }

  if (request.mode === 'navigate') {
    event.respondWith(networkFirst(request))
  } else if (STATIC_FILE.test(url.pathname)) {
    event.respondWith(cacheFirst(event))
  }
})

// ---- Push notifications ----
// The server sends { title, body, url } (Common/Push/PushPayload.cs).

function readPayload(data) {
  try {
    return data?.json() ?? {}
  } catch {
    return {}
  }
}

// Every push must show a notification, so a payload that cannot be read still shows the app's name.
async function showPush(data) {
  const { title, body, url } = readPayload(data)
  await self.registration.showNotification(title || 'CampusMarket', {
    body,
    icon: '/icons/icon-192.png',
    data: { url },
  })
}

// Focuses the tab that already shows the page, otherwise opens it. Only pages of this site are opened.
async function openPage(path) {
  let url = new URL(path || '/', self.location.origin)
  if (url.origin !== self.location.origin) url = new URL('/', self.location.origin)

  const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true })
  const open = windows.find((client) => client.url === url.href)
  if (open) return open.focus()
  return self.clients.openWindow(url.href)
}

self.addEventListener('push', (event) => event.waitUntil(showPush(event.data)))
self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  event.waitUntil(openPage(event.notification.data?.url))
})
