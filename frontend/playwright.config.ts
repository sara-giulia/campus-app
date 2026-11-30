import { defineConfig, devices } from '@playwright/test'
import { BASE_URL, STUDENT_STORAGE_STATE } from './e2e/support/env.ts'

// End-to-end tests (frontend/e2e). How to run them: .claude/skills/e2e-testing/SKILL.md.
// The API (with Email__Host pointing at Mailpit), PostgreSQL and Mailpit must already be running;
// locally the Vite dev server is started here when it is not running yet, in CI the workflow starts `vite preview`.
const isCI = !!process.env.CI

export default defineConfig({
  testDir: './e2e',
  // A test never waits for a fixed time; these are upper bounds, not delays.
  timeout: 30_000,
  expect: { timeout: 10_000 },
  forbidOnly: isCI,
  // A flaky test must be fixed, not retried. One worker in CI: every login shares the
  // 5-per-minute limit of the API's "login" policy (one IP address for all the tests).
  retries: 0,
  workers: isCI ? 1 : undefined,
  fullyParallel: false,
  reporter: isCI
    ? [['github'], ['html', { open: 'never' }]]
    : [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: BASE_URL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'off',
  },
  projects: [
    {
      // Creates a Student and logs in once through the API, then saves the storageState.
      name: 'setup',
      testMatch: /.*\.setup\.ts/,
    },
    {
      name: 'chromium',
      testIgnore: /.*\.setup\.ts/,
      dependencies: ['setup'],
      use: { ...devices['Desktop Chrome'], storageState: STUDENT_STORAGE_STATE },
    },
  ],
  webServer: isCI
    ? undefined
    : {
        command: 'npm run dev',
        url: BASE_URL,
        reuseExistingServer: true,
        timeout: 60_000,
      },
})
