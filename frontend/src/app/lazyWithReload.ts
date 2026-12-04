import { lazy, type ComponentType } from 'react'

// After a deploy the old index.html can ask for page chunks that no longer exist (their file names change
// with every build). The first failure reloads the page once, which gets the new index.html; if it fails
// again, ChunkLoadError reaches LazyPage, which shows "Reîncarcă" instead of the error page.
const RELOADED_KEY = 'campusmarket.chunkReloaded'

export class ChunkLoadError extends Error {
  constructor(cause: unknown) {
    super('A page of the app could not be loaded.', { cause })
    this.name = 'ChunkLoadError'
  }
}

function reloadedOnce(): boolean {
  try {
    return sessionStorage.getItem(RELOADED_KEY) !== null
  } catch {
    // No sessionStorage (private mode): never reload by itself, so it cannot loop.
    return true
  }
}

function setReloaded(value: boolean) {
  try {
    if (value) sessionStorage.setItem(RELOADED_KEY, '1')
    else sessionStorage.removeItem(RELOADED_KEY)
  } catch {
    // Nothing to remember without sessionStorage.
  }
}

// lazy() for a page: lazyWithReload(() => import('./MetricsPage').then((m) => ({ default: m.MetricsPage })))
export function lazyWithReload<T extends ComponentType<object>>(load: () => Promise<{ default: T }>) {
  return lazy<T>(async () => {
    try {
      const module = await load()
      setReloaded(false)
      return module
    } catch (error) {
      if (!reloadedOnce()) {
        setReloaded(true)
        window.location.reload()
        // The page is going away: never resolve, so nothing else is drawn meanwhile.
        return new Promise<{ default: T }>(() => {})
      }
      throw new ChunkLoadError(error)
    }
  })
}

// "Reîncarcă" on the message: a plain reload, the flag stays so a new failure shows the message again.
export function reloadPage() {
  window.location.reload()
}
