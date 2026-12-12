// Where the API is: on the same origin as the page, so API_URL is "" and requests go to /api/v1/... on the
// current host. In production the API serves the frontend; in development and in `vite preview` Vite
// forwards /api to the API (vite.config.ts). The refresh cookie only works this way (SameSite=Strict, no
// cross-origin credentials), so leave VITE_API_URL unset.
export const API_URL: string = withoutTrailingSlashes(import.meta.env.VITE_API_URL ?? '')

// Every endpoint lives under /api/v1 (except /health).
export const API_PREFIX = '/api/v1'

// OAuth 2.0 Web Client ID for Google Identity Services. Empty when sign-in with Google
// is not configured for this build; the "Continue with Google" button hides itself then.
// Trim so a stray newline in .env.local does not break the API call to Google.
export const GOOGLE_CLIENT_ID: string = (import.meta.env.VITE_GOOGLE_CLIENT_ID ?? '').trim()

// "https://host/" → "https://host" (a loop, not a regex, so it never backtracks).
function withoutTrailingSlashes(url: string): string {
  let end = url.length
  while (end > 0 && url[end - 1] === '/') end--
  return url.slice(0, end)
}
