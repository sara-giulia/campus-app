import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { answer } from '../../test/apiClient'
import { LiveEventsContext, type LiveEventsState } from '../live/LiveEventsContext'
import type { LiveEvent } from '../live/liveEvents'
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

  it('given an unread notification when "mark read" is clicked then calls the API and refreshes the badge', async () => {
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { user } = openPage()
    await screen.findByText(/Ana/)
    await user.click(screen.getByRole('button', { name: t('notifications.markRead') }))

    await waitFor(() => expect(api.post).toHaveBeenCalledWith('/members/me/notifications/n-1/read'))
    expect(notifState.refresh).toHaveBeenCalled()
  })

  it('given "mark all" is clicked when there are unread then calls the all-read endpoint', async () => {
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { user } = openPage()
    await screen.findByText(/Ana/)
    await user.click(screen.getByRole('button', { name: t('notifications.markAll') }))

    await waitFor(() => expect(api.post).toHaveBeenCalledWith('/members/me/notifications/read-all'))
  })

  it('given no unread when rendered then disables the "mark all" button', async () => {
    answer('get', { [PATH]: { items: [notification({ readAt: '2026-06-15T13:00:00Z' })], totalCount: 1, unreadCount: 0 } })

    openPage()
    await screen.findByText(/Ana/)

    expect(screen.getByRole('button', { name: t('notifications.markAll') })).toBeDisabled()
  })

  it('given a ListingExpired notification when rendered then links to /my/listings instead of the listing', async () => {
    answer('get', {
      [PATH]: {
        items: [notification({ type: 'ListingExpired', message: 'Algebra expired', listingId: 'l-1' } as Partial<NotificationItem>)],
        totalCount: 1,
        unreadCount: 1,
      },
    })

    openPage()

    expect(await screen.findByRole('link', { name: t('notifications.renew') })).toHaveAttribute('href', '/my/listings')
  })

  it('given a ListingSold notification when rendered then shows the leave-review link', async () => {
    answer('get', {
      [PATH]: {
        items: [notification({ type: 'ListingSold', message: 'Listing sold', listingId: 'l-1' } as Partial<NotificationItem>)],
        totalCount: 1,
        unreadCount: 1,
      },
    })

    openPage()

    expect(await screen.findByRole('link', { name: t('notifications.leaveReview') })).toHaveAttribute('href', '/listings/l-1?review=1')
  })

  it('given markOne when the api rejects then shows the error', async () => {
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })
    vi.mocked(api.post).mockRejectedValueOnce(new ApiError(0, 'Network.Unreachable', ''))

    const { user } = openPage()
    await screen.findByText(/Ana/)
    await user.click(screen.getByRole('button', { name: t('notifications.markRead') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given markAll when the api rejects then shows the error', async () => {
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })
    vi.mocked(api.post).mockRejectedValueOnce(new ApiError(0, 'Network.Unreachable', ''))

    const { user } = openPage()
    await screen.findByText(/Ana/)
    await user.click(screen.getByRole('button', { name: t('notifications.markAll') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given a reconnected live event when fired then re-queries the current page', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    const live: LiveEventsState = {
      connected: true,
      subscribe: (cb) => {
        subscribers.push(cb)
        return () => {}
      },
    }
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })

    renderPage(
      <LiveEventsContext.Provider value={live}>
        <NotificationsContext.Provider value={notifState}>
          <NotificationsPage />
        </NotificationsContext.Provider>
      </LiveEventsContext.Provider>,
      { member: STUDENT },
    )

    await screen.findByText(/Ana/)
    answer('get', { [PATH]: { items: [notification({ id: 'n-2', message: 'Reconnected refresh' })], totalCount: 1, unreadCount: 1 } })
    subscribers[0]!({ type: 'reconnected', conversationId: null })

    await waitFor(() => expect(screen.getByText(/Reconnected refresh/)).toBeVisible())
  })

  it('given a message live event when fired then does not re-query (ignored)', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    const live: LiveEventsState = {
      connected: true,
      subscribe: (cb) => {
        subscribers.push(cb)
        return () => {}
      },
    }
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })

    renderPage(
      <LiveEventsContext.Provider value={live}>
        <NotificationsContext.Provider value={notifState}>
          <NotificationsPage />
        </NotificationsContext.Provider>
      </LiveEventsContext.Provider>,
      { member: STUDENT },
    )

    await screen.findByText(/Ana/)
    const callsBefore = vi.mocked(api.get).mock.calls.length
    subscribers[0]!({ type: 'message', conversationId: 'c-1' })
    await new Promise((r) => setTimeout(r, 20))
    expect(vi.mocked(api.get).mock.calls.length).toBe(callsBefore)
  })

  it('given the page fetch aborts when unmounted then does not set the error', async () => {
    answer('get', { [PATH]: new DOMException('aborted', 'AbortError') })

    openPage()

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByText(t('error.Network.Unreachable'))).not.toBeInTheDocument()
  })

  it('given a live notification event when fired then re-queries the current page', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    const live: LiveEventsState = {
      connected: true,
      subscribe: (cb) => {
        subscribers.push(cb)
        return () => subscribers.splice(subscribers.indexOf(cb), 1)
      },
    }
    answer('get', { [PATH]: { items: [notification()], totalCount: 1, unreadCount: 1 } })

    renderPage(
      <LiveEventsContext.Provider value={live}>
        <NotificationsContext.Provider value={notifState}>
          <NotificationsPage />
        </NotificationsContext.Provider>
      </LiveEventsContext.Provider>,
      { member: STUDENT },
    )

    await screen.findByText(/Ana/)
    answer('get', { [PATH]: { items: [notification({ id: 'n-2', message: 'Another' })], totalCount: 1, unreadCount: 1 } })
    subscribers[0]!({ type: 'notification', conversationId: null })

    await waitFor(() => expect(screen.getByText(/Another/)).toBeVisible())
  })
})
