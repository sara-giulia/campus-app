// "login" rate-limit budget of a full run, per minute per IP, shared by /auth/login, /auth/login/verify-code,
// /auth/login/resend-code and /auth/forgot-password. The e2e limit is RateLimiting__LoginPermitLimit=50 (e2e.yml and
// the local command of the e2e-testing skill); production keeps the default of 5.
//   auth.setup.ts            API login of the shared Student                         1
//   login.spec.ts            UI login of a Student without 2FA                       1
//   login.spec.ts            UI login with a wrong password                          1
//   two-factor.spec.ts       UI login of the Admin + verify-code                     2
//   messaging.spec.ts        API login of the buyer                                  1
//   reservation-sale.spec.ts API login of the buyer                                  1
//   review.spec.ts           API login of the buyer                                  1
//   report-listing.spec.ts   API login of the seller                                 1
//   moderation.spec.ts       API login of the seller, Admin API login + verify-code  3
//   total                                                                           12 (keep <= 25 of the 50,
//                                                                                       so two runs in one minute fit)
// A wrong 2FA code is not tested here: the integration test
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
