// 2 "login" permits (the shared Student, the buyer's API login); the budget of the whole run is at the top of login.spec.ts.
import { expect } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import {
  confirmSale,
  createPublishedListing,
  getMyProfile,
  getReservationId,
  reserveListing,
  studentAccessToken,
} from './support/api.ts'
import { newMember, openAs, text } from './support/session.ts'
import { uniqueTitle, uniqueToken } from './support/testData.ts'
import { test } from './support/test.ts'

test.describe('Review', () => {
  test('Given_CompletedPurchase_When_BuyerLeavesAReview_Then_SellerProfileShowsIt', async ({ page, browser }) => {
    const sellerToken = await studentAccessToken()
    const { id: sellerId } = await getMyProfile(sellerToken)
    const { title } = uniqueTitle('Halat laborator')
    const listingId = await createPublishedListing(sellerToken, { title, category: 'LabEquipment', condition: 'Good', price: 40 })
    const buyer = await newMember('buyer')
    await reserveListing(buyer.tokens.token, listingId)
    await confirmSale(sellerToken, listingId, await getReservationId(buyer.tokens.token, listingId))
    const comment = `Vânzător punctual și amabil ${uniqueToken()}`
    const buyerPage = await openAs(browser, buyer.tokens)
    await buyerPage.goto('/my/reservations')

    const row = buyerPage.getByRole('article').filter({ has: buyerPage.getByRole('heading', { name: title, exact: true }) })
    await row.getByRole('button', { name: ro['myReservations.review'], exact: true }).click()
    await row.getByRole('radio', { name: text('reviews.form.starsLabel', { value: 5 }) }).check()
    await row.getByLabel(ro['reviews.form.comment'], { exact: true }).fill(comment)
    await row.getByRole('button', { name: ro['reviews.form.submit'], exact: true }).click()
    await expect(row.getByText(ro['myReservations.reviewSent'], { exact: true })).toBeVisible()

    await page.goto(`/members/${sellerId}`)
    const review = page.getByRole('listitem').filter({ has: page.getByText(comment, { exact: true }) })
    await expect(review).toBeVisible()
    await expect(review.getByLabel(text('reviews.seller.ratingOf5', { rating: 5 }))).toBeVisible()
    await buyerPage.context().close()
  })
})
