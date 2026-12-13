// 2 "login" permits (the shared Student, the buyer's API login); the budget of the whole run is at the top of login.spec.ts.
import { expect } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { createPublishedListing, studentAccessToken } from './support/api.ts'
import { newMember, openAs } from './support/session.ts'
import { uniqueTitle, uniqueToken } from './support/testData.ts'
import { test } from './support/test.ts'

test.describe('Messaging', () => {
  test('Given_PublishedListing_When_BuyerFindsItAndWritesAndSellerReplies_Then_BothSeeTheConversation', async ({ page, browser }) => {
    const { title, token } = uniqueTitle('Manual chimie organică')
    await createPublishedListing(await studentAccessToken(), { title, category: 'Textbook', condition: 'Good', price: 30 })
    const buyer = await newMember('buyer')
    const buyerPage = await openAs(browser, buyer.tokens)
    const question = `Mai este disponibil ${uniqueToken()}`
    const reply = `Da, este disponibil ${uniqueToken()}`
    const buyerLive = buyerPage.waitForResponse((r) => r.url().includes('/members/me/events') && r.ok())
    await buyerPage.goto('/listings')
    await buyerLive

    await buyerPage.getByLabel(ro['listings.browse.search'], { exact: true }).fill(token)
    await buyerPage.getByRole('button', { name: ro['listings.browse.search'], exact: true }).click()
    await buyerPage.getByRole('heading', { name: title, exact: true }).click()
    await buyerPage.getByLabel(ro['listingPage.writeToSeller'], { exact: true }).fill(question)
    await buyerPage.getByRole('button', { name: ro['listingPage.sendMessage'], exact: true }).click()
    await expect(buyerPage).toHaveURL(/\/messages\/[0-9a-f-]+$/)
    const conversationId = buyerPage.url().split('/messages/')[1]
    await page.goto(`/messages/${conversationId}`)
    const sellerThread = page.getByRole('region', { name: ro['messages.title'], exact: true })
    const buyerThread = buyerPage.getByRole('region', { name: ro['messages.title'], exact: true })
    await expect(sellerThread.getByText(question, { exact: true })).toBeVisible()
    await page.getByPlaceholder(ro['messages.placeholder'], { exact: true }).fill(reply)
    await page.getByRole('button', { name: ro['messages.send'], exact: true }).click()

    await expect(sellerThread.getByText(reply, { exact: true })).toBeVisible()
    await expect(buyerThread.getByText(question, { exact: true })).toBeVisible()
    await expect(buyerThread.getByText(reply, { exact: true })).toBeVisible()
    await buyerPage.context().close()
  })
})
