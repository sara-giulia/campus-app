import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { LiveEventsContext, type LiveEventsState } from '../live/LiveEventsContext'
import { NotificationsContext, type NotificationsState } from './NotificationsContext'
import { renderPage, STUDENT, t } from '../../test/render'
import { NotificationsPage } from './NotificationsPage'
import type { NotificationItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const PATH = '/members/me/notifications?page=1&pageSize=10'

const liveState: LiveEventsState = { connected: true, subscribe: () => () => {} }
const notifState: NotificationsState = { unreadCount: 2, refresh: vi.fn(), setOpenConversationListing: vi.fn() }

function openPage() {
  return renderPage(
    <LiveEventsContext.Provider value={liveState}>
      <NotificationsContext.Provider value={notifState}>
        <NotificationsPage />
      </NotificationsContext.Provider>
    </LiveEventsContext.Provider>,
    { member: STUDENT },
  )
}

function notification(overrides: Partial<NotificationItem> = {}): NotificationItem {
  return {
    id: 'n-1',
    type: 'ReservationCreated',
    message: 'Ana reserved Algebra',
    occurredAt: '2026-06-15T12:00:00Z',
    readAt: null,
    data: {},
    ...overrides,
  } as NotificationItem
}

describe('NotificationsPage', () => {
  it('given notifications when the page opens then shows them', async () => {
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })

    openPage()

    expect(await screen.findByText(/Ana/)).toBeVisible()
  })

  it('given no notifications when the page opens then shows the empty state', async () => {
    answer('get', { [PATH]: { items: [], totalCount: 0, unreadCount: 0 } })

    openPage()

    expect(await screen.findByText(t('notifications.emptyTitle'))).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { [PATH]: new ApiError(0, 'Network.Unreachable', '') })

    openPage()

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })
})
