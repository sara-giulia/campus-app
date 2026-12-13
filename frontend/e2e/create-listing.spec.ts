import { expect } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { uniqueTitle } from './support/testData.ts'
import { test } from './support/test.ts'

test.describe('Create listing', () => {
  test('Given_LoggedInStudent_When_PublishingAListingWithAPhoto_Then_SeesItOnItsListingPage', async ({ page }) => {
    const { title } = uniqueTitle('Dicționar englez-român')
    await page.goto('/listings/new')
    const created = page.waitForResponse(
      (response) => response.request().method() === 'POST' && /\/api\/v1\/listings$/.test(response.url()),
    )

    await page.getByLabel(ro['listingForm.title'], { exact: true }).fill(title)
    await page.getByLabel(ro['listingForm.category'], { exact: true }).selectOption('Textbook')
    await page.getByLabel(ro['listingForm.condition'], { exact: true }).selectOption('Good')
    await page.getByLabel(ro['listingForm.price'], { exact: true }).fill('30')
    await page.locator('input[type="file"]').setInputFiles('e2e/fixtures/listing-photo.jpg')
    await page.getByRole('button', { name: ro['listings.action.publish'], exact: true }).click()
    const { id } = (await (await created).json()) as { id: string }
    await expect(page).toHaveURL(/\/my\/listings$/)
    await page.goto(`/listings/${id}`)

    await expect(page.getByRole('heading', { level: 1, name: title, exact: true })).toBeVisible()
    await expect(page.getByRole('img', { name: title, exact: true })).toBeVisible()
  })
})
