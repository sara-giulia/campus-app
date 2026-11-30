// Unique test data, so tests are independent of each other, of the order they run in and of
// earlier runs on the same database (the local database on port 5433 is not emptied between runs).

import { randomUUID } from 'node:crypto'

// Domain used only by the e2e tests: easy to recognise (and to clean up) in the database and in Mailpit.
export const TEST_EMAIL_DOMAIN = 'e2e.campusmarket.local'

// Satisfies the API's password rule (at least 8 characters, RegisterHandler.MinPasswordLength).
export const TEST_PASSWORD = 'E2e-Password-2026'

// Short, lower-case, unique per call: a time part plus a random part (safe across parallel workers).
export function uniqueToken(): string {
  return `${Date.now().toString(36)}${randomUUID().replaceAll('-', '').slice(0, 6)}`
}

// e2e-student-<token>@e2e.campusmarket.local
export function uniqueEmail(prefix = 'student'): string {
  return `e2e-${prefix}-${uniqueToken()}@${TEST_EMAIL_DOMAIN}`
}

// A member name between 2 and 100 characters (Member.ValidateName).
export function uniqueName(prefix = 'E2E Student'): string {
  return `${prefix} ${uniqueToken()}`
}

// A listing title that a keyword search finds by its token alone (max 100 characters, ListingForm).
export function uniqueTitle(base = 'E2E listing'): { title: string; token: string } {
  const token = `e2e${uniqueToken()}`
  return { title: `${base} ${token}`.slice(0, 100), token }
}
