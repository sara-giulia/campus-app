// 3 "login" permits (the seller's API login, the Admin's API login + verify-code); the budget of the whole run is
// at the top of login.spec.ts.
import { expect, test } from '@playwright/test'
import { ro } from '../src/i18n/ro/index.ts'
import { createPublishedListing, loginAdminThroughApi, reportListing, studentAccessToken } from './support/api.ts'
import { newMember, openAs } from './support/session.ts'
import { uniqueTitle, uniqueToken } from './support/testData.ts'

test.describe('Moderation', () => {
  test('Given_ReportedListing_When_AdminHidesIt_Then_ItLeavesTheQueueAndAppearsInTheAuditLog', async ({ browser }) => {
    const seller = await newMember('seller')
    const { title } = uniqueTitle('Notițe copiate')
    const listingId = await createPublishedListing(seller.tokens.token, { title, category: 'Notes', condition: 'Good', price: 5 })
    await reportListing(await studentAccessToken(), listingId, `Anunț duplicat ${uniqueToken()}`)
    const adminPage = await openAs(browser, await loginAdminThroughApi())
    await adminPage.goto('/admin/moderation')
    const queued = adminPage.getByRole('article').filter({ has: adminPage.getByRole('heading', { name: title, exact: true }) })
    await expect(queued).toBeVisible()

    adminPage.once('dialog', (dialog) => dialog.accept())
    await queued.getByRole('button', { name: ro['moderation.hide'], exact: true }).click()

    await expect(queued).toHaveCount(0)
    await adminPage.goto('/admin/audit-log')
    await adminPage.getByRole('combobox', { name: ro['auditLog.filter.action'], exact: true }).selectOption('ListingHidden')
    const entry = adminPage
      .getByRole('row')
      .filter({ has: adminPage.getByRole('link', { name: `${ro['auditLog.target.Listing']} ${listingId}`, exact: true }) })
    await expect(entry.getByRole('cell', { name: ro['auditLog.action.ListingHidden'], exact: true })).toBeVisible()
    await adminPage.context().close()
  })
})
