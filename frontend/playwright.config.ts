import { defineConfig, devices } from '@playwright/test'
import { BASE_URL, STUDENT_STORAGE_STATE } from './e2e/support/env.ts'

// End-to-end tests (frontend/e2e). How to run them: .claude/skills/e2e-testing/SKILL.md.
// The API (with Email__Host pointing at Mailpit), PostgreSQL and Mailpit must already be running;
// locally the Vite dev server is started here when it is not running yet, in CI the workflow starts `vite preview`.
const isCI = !!process.env.CI

// Specs that log the seeded Admin in through its emailed 2FA code (one Mailpit mailbox): each one deletes and reads
// that mailbox, so two of them must never run at the same time (see the admin-mailbox projects below).
const ADMIN_MAILBOX_SPECS = [/two-factor\.spec\.ts/, /moderation\.spec\.ts/]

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
      testIgnore: [/.*\.setup\.ts/, ...ADMIN_MAILBOX_SPECS],
      dependencies: ['setup'],
      use: { ...devices['Desktop Chrome'], storageState: STUDENT_STORAGE_STATE },
    },
    // The tests that read the seeded Admin's 2FA emails in Mailpit (same mailbox) run one after the other, never in
    // parallel: admin-mailbox-2 starts only when admin-mailbox-1 is done. Both run next to chromium.
    {
      name: 'admin-mailbox-1',
      testMatch: ADMIN_MAILBOX_SPECS[0],
      dependencies: ['setup'],
      use: { ...devices['Desktop Chrome'], storageState: STUDENT_STORAGE_STATE },
    },
    {
      name: 'admin-mailbox-2',
      testMatch: ADMIN_MAILBOX_SPECS[1],
      dependencies: ['setup', 'admin-mailbox-1'],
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
