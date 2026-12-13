import { expect, test } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { TEST_PASSWORD, uniqueEmail, uniqueName } from './support/testData.ts'

// Registration is for a visitor: start logged out (the register page sends a logged-in user home).
test.use({ storageState: { cookies: [], origins: [] } })

test.describe('Register', () => {
  test('Given_NewVisitor_When_RegisteringThroughTheForm_Then_SeesTheAccountCreatedScreenAndGoesToLogin', async ({ page }) => {
    const email = uniqueEmail()
    await page.goto('/register')

    await page.getByLabel(ro['auth.register.name'], { exact: true }).fill(uniqueName())
    await page.getByLabel(ro['login.email'], { exact: true }).fill(email)
    await page.getByLabel(ro['login.password'], { exact: true }).fill(TEST_PASSWORD)
    await page.getByLabel(ro['auth.confirmPassword'], { exact: true }).fill(TEST_PASSWORD)
    await page.getByRole('button', { name: ro['auth.register.submit'], exact: true }).click()

    await expect(page.getByRole('heading', { name: ro['auth.register.createdTitle'], exact: true })).toBeVisible()
    await expect(page.getByText(email, { exact: true })).toBeVisible()
    await page.getByRole('main').getByRole('link', { name: ro['layout.login'], exact: true }).click()
    await expect(page).toHaveURL(/\/login$/)
    await expect(page.getByRole('heading', { name: ro['login.title'], exact: true })).toBeVisible()
  })
})
