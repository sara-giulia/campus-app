// Registers public/sw.js once the page has loaded, so it does not compete with the first render.
// Production builds only: in development a cache would hide code changes.
export function registerServiceWorker(isProduction: boolean): void {
  if (!isProduction || !('serviceWorker' in navigator)) return

  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js').catch((error: unknown) => {
      // The app works without it, so a failure is only logged.
      console.warn('Service worker registration failed', error)
    })
  })
}
