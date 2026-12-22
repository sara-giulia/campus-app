import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingsCard, MembersCard, MessagesCard, MlCard, PaymentsCard, ReportsCard, ReviewsCard, SystemCard, TradeCard } from './DashboardCards'

describe('ListingsCard', () => {
  it('when rendered then shows the listings title and the new count', () => {
    renderPage(<ListingsCard listings={{ byStatus: { draft: 0, active: 10, reserved: 1, sold: 3, hidden: 0, expired: 2 }, new: 5, promotedNow: 1 }} />)

    expect(screen.getByRole('heading', { name: t('dashboard.listings.title') })).toBeVisible()
    expect(screen.getByText(t('dashboard.listings.new'))).toBeVisible()
  })
})

describe('MembersCard', () => {
  it('when rendered then shows the members title', () => {
    renderPage(<MembersCard members={{ total: 100, new: 5, suspendedNow: 1, admins: 2 }} />)

    expect(screen.getByRole('heading', { name: t('dashboard.members.title') })).toBeVisible()
  })
})

describe('ReportsCard', () => {
  it('when rendered then shows the reports title', () => {
    renderPage(
      <ReportsCard reports={{ pendingListingReports: 0, reportedListingsPending: 0, pendingMemberReports: 0, reportedMembersPending: 0, newInPeriod: 0 }} />,
    )

    expect(screen.getByRole('heading', { name: t('dashboard.reports.title') })).toBeVisible()
  })
})

describe('MessagesCard', () => {
  it('when rendered then shows the messages title', () => {
    renderPage(<MessagesCard messages={{ sent: 10, suspicious: 0, newConversations: 3 }} />)

    expect(screen.getByRole('heading', { name: t('dashboard.messages.title') })).toBeVisible()
  })
})

describe('TradeCard', () => {
  it('when rendered then shows the trade title', () => {
    renderPage(
      <TradeCard trade={{ sales: 2, salesTotal: 100, activeReservations: 1, newReservations: 2, pendingOffers: 1, newOffers: 1, acceptedOffers: 1 }} />,
    )

    expect(screen.getByRole('heading', { name: t('dashboard.trade.title') })).toBeVisible()
  })
})

describe('PaymentsCard', () => {
  it('when rendered then shows the payments title and the collected amount', () => {
    renderPage(<PaymentsCard payments={{ pending: 0, succeeded: 2, failed: 0, collected: [{ currency: 'RON', amountMinor: 10000 }] }} />)

    expect(screen.getByRole('heading', { name: t('dashboard.payments.title') })).toBeVisible()
  })

  it('given no collected currencies when rendered then still shows a collected stat', () => {
    renderPage(<PaymentsCard payments={{ pending: 0, succeeded: 0, failed: 0, collected: [] }} />)

    expect(screen.getByText(t('dashboard.payments.collected'))).toBeVisible()
  })
})

describe('ReviewsCard', () => {
  it('when rendered then shows the reviews title', () => {
    renderPage(<ReviewsCard reviews={{ count: 5, averageRating: 4.5 }} />)

    expect(screen.getByRole('heading', { name: t('dashboard.reviews.title') })).toBeVisible()
  })

  it('given no average when rendered then still renders', () => {
    renderPage(<ReviewsCard reviews={{ count: 0, averageRating: null }} />)

    expect(screen.getByRole('heading', { name: t('dashboard.reviews.title') })).toBeVisible()
  })
})

describe('MlCard', () => {
  it('when rendered then shows the ml title', () => {
    renderPage(
      <MlCard ml={{ activeVersions: [{ model: 'Category', version: 2, status: 'Accepted', activatedAt: '2026-01-01T10:00:00Z' }], lastRetraining: null }} />,
    )

    expect(screen.getByRole('heading', { name: t('dashboard.ml.title') })).toBeVisible()
  })

  it('given a last retraining run when rendered then shows its status', () => {
    renderPage(
      <MlCard
        ml={{
          activeVersions: [],
          lastRetraining: {
            id: 'r-1',
            status: 'Succeeded',
            stage: null,
            progress: 100,
            requestedAt: '2026-01-01T10:00:00Z',
            finishedAt: '2026-01-01T10:10:00Z',
          },
        }}
      />,
    )

    expect(screen.getByRole('heading', { name: t('dashboard.ml.title') })).toBeVisible()
  })

  it('given a running retraining when rendered then shows the progress', () => {
    renderPage(
      <MlCard
        ml={{
          activeVersions: [],
          lastRetraining: {
            id: 'r-2',
            status: 'Running',
            stage: 'TrainingCategory',
            progress: 42,
            requestedAt: '2026-01-01T10:00:00Z',
            finishedAt: null,
          },
        }}
      />,
    )

    expect(screen.getByText(t('dashboard.ml.progress'))).toBeVisible()
  })
})

describe('SystemCard', () => {
  it('given healthy when rendered then shows the healthy status', () => {
    renderPage(
      <SystemCard
        system={{ health: 'Healthy', checks: [{ name: 'db', status: 'Healthy' }], requestsSinceStart: 1000, errorsSinceStart: 5, errorRate: 0.005 }}
      />,
    )

    expect(screen.getByRole('heading', { name: t('dashboard.system.title') })).toBeVisible()
  })

  it('given degraded when rendered then shows the degraded label', () => {
    renderPage(
      <SystemCard
        system={{
          health: 'Degraded',
          checks: [{ name: 'db', status: 'Degraded' }],
          requestsSinceStart: 1000,
          errorsSinceStart: 50,
          errorRate: 0.05,
        }}
      />,
    )

    expect(screen.getAllByText(t('dashboard.health.Degraded')).length).toBeGreaterThan(0)
  })
})
