import { expect, test } from '@playwright/test'
import { ro } from '../src/i18n/ro.ts'
import { createDraftListing, createPublishedListing, studentAccessToken, type NewListing } from './support/api.ts'
import { text } from './support/session.ts'
import { uniqueTitle } from './support/testData.ts'

function newListing(): NewListing {
  return { title: uniqueTitle('Calculator Casio').title, category: 'Textbook', condition: 'Good', price: 45 }
}

test.describe('Edit draft', () => {
  test('Given_ADraft_When_OpeningItForEditing_Then_SeesTheSuggestionsAndKeepsItsPriceAndCategory', async ({ page }) => {
    const id = await createDraftListing(await studentAccessToken(), newListing())
    await page.goto(`/my/listings/${id}/edit`)

    await page.getByRole('button', { name: ro['listingForm.suggestCategory'], exact: true }).click()

    await expect(page.getByText(text('listingForm.priceRange'))).toBeVisible()
    await expect(page.getByRole('button', { name: text('listingForm.usePrice') })).toBeVisible()
    await expect(page.getByText(ro['listingForm.estimateHint'], { exact: true })).toBeVisible()
    await expect(page.getByText(ro['listingForm.categorySuggestion'], { exact: true })).toBeVisible()
    await expect(page.getByRole('button', { name: ro['listingForm.suggestCategory'], exact: true })).toBeEnabled()
    await expect(page.getByLabel(ro['listingForm.price'], { exact: true })).toHaveValue('45')
    await expect(page.getByLabel(ro['listingForm.category'], { exact: true })).toHaveValue('Textbook')
  })

  test('Given_APublishedListing_When_OpeningItForEditing_Then_SeesNoSuggestions', async ({ page }) => {
    const id = await createPublishedListing(await studentAccessToken(), newListing())

    await page.goto(`/my/listings/${id}/edit`)

    await expect(page.getByRole('button', { name: ro['listings.action.saveChanges'], exact: true })).toBeVisible()
    await expect(page.getByText(ro['listingForm.estimateHint'], { exact: true })).toBeHidden()
  })
})
