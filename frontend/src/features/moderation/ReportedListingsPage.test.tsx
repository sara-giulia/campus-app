import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { ReportedListingsPage } from './ReportedListingsPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const FIRST_PAGE = '/moderation/listings?page=1&pageSize=20'

function item(overrides: Record<string, unknown> = {}) {
  return {
    listingId: 'l-1',
    title: 'Algebra',
    sellerId: 's-1',
    status: 'Active',
    reportCount: 2,
    flaggedAsSpam: false,
    spamProbability: null,
    lastReportedAt: '2026-01-01T10:00:00Z',
    reasons: ['Spam', 'Spam'],
    ...overrides,
  }
}

function listed(items: ReturnType<typeof item>[]) {
  return { items, count: items.length, totalCount: items.length, page: 1, pageSize: 20 }
}

describe('ReportedListingsPage', () => {
  let confirmSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true)
  })

  afterEach(() => {
    confirmSpy.mockRestore()
  })

  it('given no reports when the page opens then shows the empty state', async () => {
    answer('get', { [FIRST_PAGE]: listed([]) })

    renderPage(<ReportedListingsPage />, { member: ADMIN })

    expect(await screen.findByText(t('moderation.emptyTitle'))).toBeVisible()
  })

  it('given a report when the page opens then shows the title and the report count', async () => {
    answer('get', { [FIRST_PAGE]: listed([item()]) })

    renderPage(<ReportedListingsPage />, { member: ADMIN })

    expect(await screen.findByRole('link', { name: 'Algebra' })).toHaveAttribute('href', '/listings/l-1')
    expect(screen.getByText(t('moderation.reportMany', { count: 2 }))).toBeVisible()
  })

  it('given one report when the page opens then shows the singular report count', async () => {
    answer('get', { [FIRST_PAGE]: listed([item({ reportCount: 1, reasons: ['Spam'] })]) })

    renderPage(<ReportedListingsPage />, { member: ADMIN })

    expect(await screen.findByText(t('moderation.reportOne'))).toBeVisible()
  })

  it('given a spam flag when the page opens then shows the spam badge with the percentage', async () => {
    answer('get', { [FIRST_PAGE]: listed([item({ flaggedAsSpam: true, spamProbability: 0.87 })]) })

    renderPage(<ReportedListingsPage />, { member: ADMIN })

    expect(await screen.findByText(t('moderation.spam', { percent: '87%' }))).toBeVisible()
  })

  it('given a spam flag without probability when the page opens then shows the badge with no percentage', async () => {
    answer('get', { [FIRST_PAGE]: listed([item({ flaggedAsSpam: true, spamProbability: null, reasons: ['Jignitor'] })]) })

    renderPage(<ReportedListingsPage />, { member: ADMIN })

    const badge = await screen.findByText((_, el) => el?.textContent === t('moderation.spam', { percent: '' }))
    expect(badge).toBeVisible()
  })

  it('given reports when the admin clicks hide then calls the api and reloads', async () => {
    answer('get', { [FIRST_PAGE]: listed([item()]) })
    answer('post', { '/moderation/listings/l-1/hide': undefined })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('moderation.hide') }))

    expect(api.post).toHaveBeenCalledWith('/moderation/listings/l-1/hide')
  })

  it('given reports when the admin dismisses then calls the api and reloads', async () => {
    answer('get', { [FIRST_PAGE]: listed([item()]) })
    answer('post', { '/moderation/listings/l-1/dismiss-reports': undefined })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('moderation.dismiss') }))

    expect(api.post).toHaveBeenCalledWith('/moderation/listings/l-1/dismiss-reports')
  })

  it('given the admin cancels the hide confirmation when the admin clicks hide then does not call the api', async () => {
    confirmSpy.mockReturnValue(false)
    answer('get', { [FIRST_PAGE]: listed([item()]) })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('moderation.hide') }))

    expect(api.post).not.toHaveBeenCalled()
  })

  it('given the admin cancels the dismiss confirmation when the admin clicks dismiss then does not call the api', async () => {
    confirmSpy.mockReturnValue(false)
    answer('get', { [FIRST_PAGE]: listed([item()]) })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('moderation.dismiss') }))

    expect(api.post).not.toHaveBeenCalled()
  })

  it('given the api fails when the admin hides then shows the error', async () => {
    answer('get', { [FIRST_PAGE]: listed([item()]) })
    answer('post', { '/moderation/listings/l-1/hide': new ApiError(0, 'Network.Unreachable', '') })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('moderation.hide') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given the api fails when the admin dismisses then shows the error', async () => {
    answer('get', { [FIRST_PAGE]: listed([item()]) })
    answer('post', { '/moderation/listings/l-1/dismiss-reports': new ApiError(0, 'Network.Unreachable', '') })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('moderation.dismiss') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given repeated reasons when the page opens then groups them with a count', async () => {
    answer('get', { [FIRST_PAGE]: listed([item({ reasons: ['Spam', 'Spam', 'Jignitor'] })]) })

    renderPage(<ReportedListingsPage />, { member: ADMIN })

    expect(await screen.findByText(/×2/)).toBeVisible()
    expect(screen.getByText('Jignitor')).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { [FIRST_PAGE]: new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<ReportedListingsPage />, { member: ADMIN })

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given the admin hides the last item on page 2 then goes back to page 1', async () => {
    const SECOND = '/moderation/listings?page=2&pageSize=20'
    answer('get', {
      [FIRST_PAGE]: {
        items: [item({ listingId: 'l-1', title: 'Algebra' }), item({ listingId: 'l-2', title: 'Fizica' })],
        count: 2,
        totalCount: 21,
        page: 1,
        pageSize: 20,
      },
      [SECOND]: { items: [item({ listingId: 'l-3', title: 'Chimie' })], count: 1, totalCount: 21, page: 2, pageSize: 20 },
    })
    answer('post', { '/moderation/listings/l-3/hide': undefined })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: '2' }))
    await screen.findByText('Chimie')
    await user.click(screen.getByRole('button', { name: t('moderation.hide') }))

    expect(await screen.findByText('Algebra')).toBeVisible()
  })

  it('given the admin dismisses the last item on page 2 then goes back to page 1', async () => {
    const SECOND = '/moderation/listings?page=2&pageSize=20'
    answer('get', {
      [FIRST_PAGE]: {
        items: [item({ listingId: 'l-1', title: 'Algebra' }), item({ listingId: 'l-2', title: 'Fizica' })],
        count: 2,
        totalCount: 21,
        page: 1,
        pageSize: 20,
      },
      [SECOND]: { items: [item({ listingId: 'l-3', title: 'Chimie' })], count: 1, totalCount: 21, page: 2, pageSize: 20 },
    })
    answer('post', { '/moderation/listings/l-3/dismiss-reports': undefined })
    const { user } = renderPage(<ReportedListingsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: '2' }))
    await screen.findByText('Chimie')
    await user.click(screen.getByRole('button', { name: t('moderation.dismiss') }))

    expect(await screen.findByText('Algebra')).toBeVisible()
  })
})
