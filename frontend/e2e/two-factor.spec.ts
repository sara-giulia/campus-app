// 2 "login" permits (login + verify-code); the budget of the whole run is at the top of login.spec.ts.
import { expect, test } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { ADMIN_EMAIL, ADMIN_PASSWORD } from './support/admin.ts'
import { deleteMessagesTo, getLatestTwoFactorCode } from './support/mailpit.ts'

test.use({ storageState: { cookies: [], origins: [] } })

test.describe('Two-factor login', () => {
  test('Given_SeededAdmin_When_LoggingInWithTheEmailedCode_Then_LandsOnTheAdminArea', async ({ page }) => {
    await deleteMessagesTo(ADMIN_EMAIL)
    await page.goto('/admin/moderation')
    await expect(page).toHaveURL(/\/login$/)

    await page.getByLabel(ro['login.email'], { exact: true }).fill(ADMIN_EMAIL)
    await page.getByLabel(ro['login.password'], { exact: true }).fill(ADMIN_PASSWORD)
    await page.getByRole('main').getByRole('button', { name: ro['login.submit'], exact: true }).click()
    const codeField = page.getByLabel(ro['login.twoFactor.codeLabel'], { exact: true })
    await expect(codeField).toBeVisible()
    await codeField.fill(await getLatestTwoFactorCode(ADMIN_EMAIL))
    await page.getByRole('button', { name: ro['login.twoFactor.submit'], exact: true }).click()

    await expect(page).toHaveURL(/\/admin\/moderation$/)
    await expect(page.getByRole('heading', { name: ro['moderation.title'], exact: true })).toBeVisible()
  })
})
