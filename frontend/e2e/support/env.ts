// Addresses and paths shared by playwright.config.ts and the e2e helpers.
// The defaults are the local ones (README "How to run"); CI sets the E2E_* variables in .github/workflows/e2e.yml.

// "http://localhost:5112/" → "http://localhost:5112" (a loop, not a regex, like src/api/config.ts).
function withoutTrailingSlash(url: string): string {
  let end = url.length
  while (end > 0 && url[end - 1] === '/') end--
  return url.slice(0, end)
}

// The web frontend (Vite dev server locally, `vite preview` in CI). Port 5173 is the only origin
// the API allows in development (Cors:AllowedOrigins in appsettings.json).
export const BASE_URL = withoutTrailingSlash(process.env.E2E_BASE_URL ?? 'http://localhost:5173')

// The API (launch profile "http"), for creating test data without going through the UI.
export const API_URL = withoutTrailingSlash(process.env.E2E_API_URL ?? 'http://localhost:5112')

// Mailpit's HTTP API (docker-compose.yml service "mailpit"): the 2FA codes are read from here.
export const MAILPIT_URL = withoutTrailingSlash(process.env.E2E_MAILPIT_URL ?? 'http://localhost:8025')

// storageState written by the setup project (a logged-in Student) and reused by the chromium project.
// The folder is git-ignored: it holds real (test) tokens.
export const STUDENT_STORAGE_STATE = 'playwright/.auth/student.json'
