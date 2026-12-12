// `test` for the specs that start logged in as the shared Student. Every test logs in again (1 "login" permit):
// a saved cookie cannot be reused, because each refresh replaces it and a second use of the old one ends every
// session of the member.
import { test as base } from '@playwright/test'
import { loginThroughApi, readStudent } from './api.ts'
import { sessionState } from './session.ts'
import { TEST_PASSWORD } from './testData.ts'

export const test = base.extend({
  // Playwright reads the fixtures a function needs from this destructuring, so it must stay even when empty.
  // oxlint-disable-next-line no-empty-pattern
  storageState: async ({}, provide) => {
    const { email } = await readStudent()
    await provide(sessionState(await loginThroughApi(email, TEST_PASSWORD)))
  },
})
