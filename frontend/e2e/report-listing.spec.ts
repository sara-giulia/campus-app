// 2 "login" permits (the shared Student, the seller's API login); the budget of the whole run is at the top of login.spec.ts.
import { expect } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { createPublishedListing } from './support/api.ts'
import { newMember } from './support/session.ts'
import { uniqueTitle, uniqueToken } from './support/testData.ts'
import { test } from './support/test.ts'

test.describe('Report listing', () => {
  test('Given_AnotherMembersListing_When_ReportingIt_Then_SeesTheThankYouNotice', async ({ page }) => {
    const seller = await newMember('seller')
    const { title } = uniqueTitle('Telefon ieftin')
    const listingId = await createPublishedListing(seller.tokens.token, { title, category: 'Electronics', condition: 'Worn', price: 10 })
    await page.goto(`/listings/${listingId}`)

    await page.getByRole('button', { name: ro['listingPage.report'], exact: true }).click()
    await page.getByLabel(ro['listingPage.reportWhy'], { exact: true }).fill(`Descrierea nu se potrivește ${uniqueToken()}`)
    await page.getByRole('button', { name: ro['listingPage.sendReport'], exact: true }).click()

    await expect(page.getByText(ro['listingPage.reportThanks'], { exact: true })).toBeVisible()
    await expect(page.getByLabel(ro['listingPage.reportWhy'], { exact: true })).toBeHidden()
  })
})
