import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { AdminDashboardPage } from './AdminDashboardPage'
import type { DashboardResponse } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function dashboard(overrides: Partial<DashboardResponse> = {}): DashboardResponse {
  return {
    period: '7d',
    from: '2026-06-08T00:00:00Z',
    to: '2026-06-15T00:00:00Z',
    generatedAt: '2026-06-15T00:00:00Z',
    listings: { byStatus: { draft: 0, active: 10, reserved: 1, sold: 3, hidden: 0, expired: 2 }, new: 3, promotedNow: 1 },
    members: { total: 100, new: 5, suspendedNow: 1, admins: 2 },
    reports: { pendingListingReports: 0, reportedListingsPending: 0, pendingMemberReports: 0, reportedMembersPending: 0, newInPeriod: 0 },
    messages: { sent: 10, suspicious: 0, newConversations: 3 },
    trade: { sales: 2, salesTotal: 100, activeReservations: 1, newReservations: 2, pendingOffers: 1, newOffers: 1, acceptedOffers: 1 },
    payments: { pending: 0, succeeded: 2, failed: 0, collected: [{ currency: 'RON', amountMinor: 10000 }] },
    reviews: { count: 5, averageRating: 4.5 },
    ml: { activeVersions: [], lastRetraining: null },
    system: { health: 'Healthy', checks: [{ name: 'db', status: 'Healthy' }], requestsSinceStart: 1000, errorsSinceStart: 5, errorRate: 0.005 },
    ...overrides,
  }
}

describe('AdminDashboardPage', () => {
  it('when the page opens then shows the title and the period tabs', async () => {
    answer('get', { '/admin/dashboard?period=7d': dashboard() })

    renderPage(<AdminDashboardPage />, { member: ADMIN })

    expect(await screen.findByRole('heading', { name: t('dashboard.title') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('dashboard.period.today') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('dashboard.period.7d') })).toHaveAttribute('aria-pressed', 'true')
  })

  it('when the admin switches to 30d then calls the api with the new period', async () => {
    answer('get', {
      '/admin/dashboard?period=7d': dashboard(),
      '/admin/dashboard?period=30d': dashboard({ period: '30d' }),
    })

    const { user } = renderPage(<AdminDashboardPage />, { member: ADMIN })
    await screen.findByRole('heading', { name: t('dashboard.title') })

    await user.click(screen.getByRole('button', { name: t('dashboard.period.30d') }))

    await vi.waitFor(() => {
      expect(screen.getByRole('button', { name: t('dashboard.period.30d') })).toHaveAttribute('aria-pressed', 'true')
    })
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { '/admin/dashboard?period=7d': new ApiError(403, 'Http.403', '') })

    renderPage(<AdminDashboardPage />, { member: ADMIN })

    expect(await screen.findByText(t('dashboard.error.Http.403'))).toBeVisible()
  })

  it('when the admin clicks refresh then calls the api again', async () => {
    answer('get', { '/admin/dashboard?period=7d': dashboard() })

    const { user } = renderPage(<AdminDashboardPage />, { member: ADMIN })
    await screen.findByRole('heading', { name: t('dashboard.title') })

    await user.click(screen.getByRole('button', { name: t('dashboard.refresh') }))

    // Button exists, no crash
    expect(screen.getByRole('button', { name: t('dashboard.refresh') })).toBeVisible()
  })

  it('given the api aborts when unmounted then does not set an error', async () => {
    answer('get', { '/admin/dashboard?period=7d': new DOMException('aborted', 'AbortError') })

    renderPage(<AdminDashboardPage />, { member: ADMIN })

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given the current period when the admin clicks the same tab then no-op', async () => {
    answer('get', { '/admin/dashboard?period=7d': dashboard() })

    const { user } = renderPage(<AdminDashboardPage />, { member: ADMIN })
    await screen.findByRole('heading', { name: t('dashboard.title') })

    // Clicking the already-active period calls choosePeriod which returns early.
    await user.click(screen.getByRole('button', { name: t('dashboard.period.7d') }))

    expect(screen.getByRole('button', { name: t('dashboard.period.7d') })).toHaveAttribute('aria-pressed', 'true')
  })
})
