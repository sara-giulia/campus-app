// 2 "login" permits (the shared Student, the buyer's API login); the budget of the whole run is at the top of login.spec.ts.
import { expect } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { confirmSale, createPublishedListing, getReservationId, studentAccessToken } from './support/api.ts'
import { newMember, openAs, text } from './support/session.ts'
import { uniqueTitle } from './support/testData.ts'
import { test } from './support/test.ts'

test.describe('Reservation and sale', () => {
  test('Given_PublishedListing_When_BuyerReservesAndSellerConfirmsTheSale_Then_BuyerSeesItCompleted', async ({ page, browser }) => {
    const sellerToken = await studentAccessToken()
    const { title } = uniqueTitle('Calculator grafic')
    const listingId = await createPublishedListing(sellerToken, { title, category: 'Electronics', condition: 'Good', price: 120 })
    const buyer = await newMember('buyer')
    const buyerPage = await openAs(browser, buyer.tokens)
    await buyerPage.goto(`/listings/${listingId}`)

    await buyerPage.getByRole('button', { name: ro['listingPage.reserve'], exact: true }).click()
    await expect(buyerPage.getByText(text('listingPage.reserved'))).toBeVisible()
    await page.goto('/my/listings')
    const sellerRow = page.getByRole('article').filter({ has: page.getByRole('heading', { name: title, exact: true }) })
    await expect(sellerRow.getByText(ro['listings.status.Reserved'], { exact: true })).toBeVisible()
    await confirmSale(sellerToken, listingId, await getReservationId(buyer.tokens.token, listingId))
    await buyerPage.goto('/my/reservations')

    const buyerRow = buyerPage.getByRole('article').filter({ has: buyerPage.getByRole('heading', { name: title, exact: true }) })
    await expect(buyerRow.getByRole('button', { name: ro['myReservations.review'], exact: true })).toBeVisible()
    await buyerPage.goto(`/listings/${listingId}`)
    await expect(buyerPage.getByRole('heading', { name: title, exact: true })).toBeVisible()
    await expect(buyerPage.getByText(ro['listings.status.Sold'], { exact: true })).toBeVisible()
    await buyerPage.context().close()
  })
})
