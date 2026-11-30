import { test as setup } from '@playwright/test'
import { loginThroughApi, registerMember, TOKENS_STORAGE_KEY } from './support/api.ts'
import { STUDENT_STORAGE_STATE } from './support/env.ts'
import { TEST_PASSWORD, uniqueEmail, uniqueName } from './support/testData.ts'

// The only place that creates the shared Student: one registration, one API login (1 "login" permit),
// then the tokens are written to localStorage and the storageState is saved for the chromium project.
setup('Given_NewStudent_When_LoggingInOnceThroughTheApi_Then_StorageStateIsSaved', async ({ page }) => {
  const email = uniqueEmail()
  await registerMember(uniqueName(), email, TEST_PASSWORD)
  const tokens = await loginThroughApi(email, TEST_PASSWORD)

  await page.goto('/')
  await page.evaluate(
    ([key, value]) => localStorage.setItem(key, value),
    [TOKENS_STORAGE_KEY, JSON.stringify(tokens)] as const,
  )

  await page.context().storageState({ path: STUDENT_STORAGE_STATE })
})
