// "login" rate-limit budget of a full run (5 per minute per IP, shared by /auth/login, /auth/login/verify-code,
// /auth/login/resend-code and /auth/forgot-password):
//   auth.setup.ts      API login of the shared Student              1
//   login.spec.ts      UI login of a Student without 2FA            1
//   login.spec.ts      UI login with a wrong password               1
//   two-factor.spec.ts UI login of the Admin + verify-code          2
//   total                                                           5 (must stay <= 5)
// A wrong 2FA code is not tested here (it would make 7): the integration test
// TwoFactorLoginTests.Given_WrongCode_When_VerifyingCode_Then_Returns400AndIncrementsAttempts covers it.
import { expect, test } from '@playwright/test'
import { ro } from '../src/i18n/ro.ts'
import { registerMember } from './support/api.ts'
import { TEST_PASSWORD, uniqueEmail, uniqueName } from './support/testData.ts'

test.use({ storageState: { cookies: [], origins: [] } })

test.describe('Login', () => {
  test('Given_StudentWithout2FA_When_LoggingInThroughTheForm_Then_LandsOnThePageItAskedFor', async ({ page }) => {
    const email = uniqueEmail()
    await registerMember(uniqueName(), email, TEST_PASSWORD)
    await page.goto('/my/listings')
    await expect(page).toHaveURL(/\/login$/)

    await page.getByLabel(ro['login.email'], { exact: true }).fill(email)
    await page.getByLabel(ro['login.password'], { exact: true }).fill(TEST_PASSWORD)
    await page.getByRole('main').getByRole('button', { name: ro['login.submit'], exact: true }).click()

    await expect(page).toHaveURL(/\/my\/listings$/)
    await expect(page.getByRole('heading', { name: ro['myListings.title'], exact: true })).toBeVisible()
  })

  test('Given_WrongPassword_When_LoggingInThroughTheForm_Then_SeesTheInvalidCredentialsError', async ({ page }) => {
    const email = uniqueEmail()
    await registerMember(uniqueName(), email, TEST_PASSWORD)
    await page.goto('/login')

    await page.getByLabel(ro['login.email'], { exact: true }).fill(email)
    await page.getByLabel(ro['login.password'], { exact: true }).fill(`${TEST_PASSWORD}-wrong`)
    await page.getByRole('main').getByRole('button', { name: ro['login.submit'], exact: true }).click()

    await expect(page.getByText(ro['login.error.InvalidCredentials'], { exact: true })).toBeVisible()
    await expect(page).toHaveURL(/\/login$/)
  })
})
