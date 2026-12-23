import { expect, type Page } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { createDraftListing, createPublishedListing, studentAccessToken, type NewListing } from './support/api.ts'
import { text } from './support/session.ts'
import { mockSuggestions, SUGGESTED } from './support/suggestions.ts'
import { uniqueTitle } from './support/testData.ts'
import { test } from './support/test.ts'

function newListing(): NewListing {
  return { title: uniqueTitle('Calculator Casio').title, category: 'Textbook', condition: 'Good', price: 45 }
}

// The "use this suggestion" buttons: one for the price, one per suggested category.
function useCategoryButton(page: Page, category: 'Electronics' | 'Notes') {
  const name = ro[`listings.category.${category}`]
  return page.getByRole('button', { name: text('listingForm.useCategory', { name }), exact: true })
}

// Registering the service worker turns the WebKit CI run into a race: its activation can intercept the
// debounced POST /listings/price-suggestion before page.route in mockSuggestions is applied. These tests
// don't exercise the PWA offline path, so block the SW at the context level.
test.use({ serviceWorkers: 'block' })

test.describe('Edit draft', () => {
  test('Given_ADraft_When_OpeningItForEditing_Then_SuggestionsChangeNothingUntilUsed', async ({ page, browserName }) => {
    // WebKit's cold start in CI (bundle + initial auth refresh) is slower; give the first suggestion
    // button more than the default 10s expect timeout to appear.
    if (browserName === 'webkit') test.slow()
    const firstSuggestionTimeout = browserName === 'webkit' ? 30_000 : undefined

    await mockSuggestions(page)
    const id = await createDraftListing(await studentAccessToken(), newListing())
    const price = page.getByLabel(ro['listingForm.price'], { exact: true })
    const category = page.getByLabel(ro['listingForm.category'], { exact: true })
    const usePrice = page.getByRole('button', { name: text('listingForm.usePrice', { price: `${SUGGESTED.price} RON` }) })
    const useTextCategory = useCategoryButton(page, SUGGESTED.textCategory)
    const usePhotoCategory = useCategoryButton(page, SUGGESTED.photoCategory)

    await page.goto(`/my/listings/${id}/edit`)

    await expect(usePrice).toBeVisible({ timeout: firstSuggestionTimeout })
    await expect(price).toHaveValue('45')
    await expect(category).toHaveValue('Textbook')

    await page.getByRole('button', { name: ro['listingForm.suggestCategory'], exact: true }).click()
    await expect(useTextCategory).toBeVisible()

    await page.locator('input[type="file"]').setInputFiles('e2e/fixtures/listing-photo.jpg')
    await expect(usePhotoCategory).toBeVisible()

    await usePrice.click()
    await expect(price).toHaveValue(String(SUGGESTED.price))
    await expect(category).toHaveValue('Textbook')

    await useTextCategory.click()
    await expect(category).toHaveValue(SUGGESTED.textCategory)

    await usePhotoCategory.click()
    await expect(category).toHaveValue(SUGGESTED.photoCategory)
  })

  test('Given_APublishedListing_When_OpeningItForEditing_Then_SeesNoSuggestions', async ({ page }) => {
    const id = await createPublishedListing(await studentAccessToken(), newListing())

    await page.goto(`/my/listings/${id}/edit`)

    await expect(page.getByRole('button', { name: ro['listings.action.saveChanges'], exact: true })).toBeVisible()
    await expect(page.getByText(ro['listingForm.estimateHint'], { exact: true })).toBeHidden()
    await expect(page.getByRole('button', { name: ro['listingForm.suggestCategory'], exact: true })).toBeHidden()
  })
})
