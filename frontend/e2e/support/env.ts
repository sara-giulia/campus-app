// Addresses and paths shared by playwright.config.ts and the e2e helpers.
// The defaults are the local ones (README "How to run"); CI sets the E2E_* variables in .github/workflows/e2e.yml.

// "http://localhost:5112/" → "http://localhost:5112" (a loop, not a regex, like src/api/config.ts).
function withoutTrailingSlash(url: string): string {
  let end = url.length
  while (end > 0 && url[end - 1] === '/') end--
  return url.slice(0, end)
}

// The web frontend (Vite dev server locally, `vite preview` in CI); it forwards /api to the API.
export const BASE_URL = withoutTrailingSlash(process.env.E2E_BASE_URL ?? 'http://localhost:5173')

// The API (launch profile "http"), for creating test data without going through the UI.
export const API_URL = withoutTrailingSlash(process.env.E2E_API_URL ?? 'http://localhost:5112')

// Mailpit's HTTP API (docker-compose.yml service "mailpit"): the 2FA codes are read from here.
export const MAILPIT_URL = withoutTrailingSlash(process.env.E2E_MAILPIT_URL ?? 'http://localhost:8025')

// The shared Student, written by the setup project: its email and an access token for the API calls of the tests.
// The folder is git-ignored: it holds a real (test) token.
export const STUDENT_FILE = 'playwright/.auth/student.json'
