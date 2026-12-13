import { expect } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { createPublishedListing, studentAccessToken } from './support/api.ts'
import { uniqueTitle } from './support/testData.ts'
import { test } from './support/test.ts'

test.describe('Search', () => {
  test('Given_PublishedListing_When_SearchingForItsKeyword_Then_FindsIt', async ({ page }) => {
    const { title, token } = uniqueTitle('Caiet notițe algebră')
    await createPublishedListing(await studentAccessToken(), { title, category: 'Notes', condition: 'Good', price: 15 })
    await page.goto('/listings')

    await page.getByLabel(ro['listings.browse.search'], { exact: true }).fill(token)
    await page.getByRole('button', { name: ro['listings.browse.search'], exact: true }).click()

    await expect(page).toHaveURL(new RegExp(`[?&]search=${token}(&|$)`))
    await expect(page.getByRole('heading', { name: title, exact: true })).toBeVisible()
  })
})
