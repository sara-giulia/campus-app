import { act, renderHook, waitFor } from '@testing-library/react'
import { useNavigate } from 'react-router'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { AuthContext, type AuthState } from '../../app/auth/AuthContext'
import type { CurrentUser } from '../../api/jwt'
import { answer, api } from '../../test/apiClient'
import { LiveEventsContext, type LiveEventsState } from '../live/LiveEventsContext'
import type { LiveEvent } from '../live/liveEvents'
import { useNotifications } from './NotificationsContext'
import { NotificationsProvider } from './NotificationsProvider'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const STUDENT: CurrentUser = { id: '11111111-1111-1111-1111-111111111111', email: 's@c.test', role: 'Student' }

function authState(user: CurrentUser | null): AuthState {
  return { user, login: vi.fn(), googleSignIn: vi.fn(), verifyTwoFactorCode: vi.fn(), logout: vi.fn() }
}

function buildWrapper(options: { user: CurrentUser | null; subscribers?: ((e: LiveEvent) => void)[] }) {
  const subs = options.subscribers ?? []
  const liveState: LiveEventsState = {
    connected: true,
    subscribe: (cb) => {
      subs.push(cb)
      return () => subs.splice(subs.indexOf(cb), 1)
    },
  }
  return ({ children }: { children: React.ReactNode }) => (
    <MemoryRouter initialEntries={['/']}>
      <AuthContext.Provider value={authState(options.user)}>
        <LiveEventsContext.Provider value={liveState}>
          <Routes>
            <Route path="*" element={<NotificationsProvider>{children}</NotificationsProvider>} />
          </Routes>
        </LiveEventsContext.Provider>
      </AuthContext.Provider>
    </MemoryRouter>
  )
}

beforeEach(() => {
  vi.useRealTimers()
})

afterEach(() => {
  vi.useRealTimers()
})

describe('NotificationsProvider', () => {
  it('given no logged-in user when mounted then exposes null and does not fetch', async () => {
    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 7, totalCount: 7 } })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: null }) })

    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadCount).toBeNull()
  })

  it('given a logged-in user when mounted then loads the unread count', async () => {
    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 5, totalCount: 5 } })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT }) })

    await waitFor(() => expect(result.current.unreadCount).toBe(5))
  })

  it('given refresh when called then forces a new fetch and skips the throttle', async () => {
    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 1, totalCount: 1 } })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT }) })
    await waitFor(() => expect(result.current.unreadCount).toBe(1))

    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 9, totalCount: 9 } })
    act(() => result.current.refresh())

    await waitFor(() => expect(result.current.unreadCount).toBe(9))
  })

  it('given a notification live event with no open conversation when fired then refreshes', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 2, totalCount: 2 } })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadCount).toBe(2))

    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 3, totalCount: 3 } })
    act(() => subscribers[0]!({ type: 'notification', conversationId: null }))

    await waitFor(() => expect(result.current.unreadCount).toBe(3))
  })

  it('given a notification live event with an open conversation when fired then marks seen offers as read and refreshes', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', {
      '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 2, totalCount: 2 },
      '/members/me/notifications?unreadOnly=true&page=1&pageSize=20': {
        items: [
          { id: 'n-1', type: 'OfferReceived', message: '', listingId: 'l-1', occurredAt: '', readAt: null, data: {} },
          { id: 'n-2', type: 'ReservationCreated', message: '', listingId: 'l-1', occurredAt: '', readAt: null, data: {} },
        ],
        unreadCount: 2,
        totalCount: 2,
      },
    })
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadCount).toBe(2))

    act(() => result.current.setOpenConversationListing('l-1'))
    act(() => subscribers[0]!({ type: 'notification', conversationId: 'c-1' }))

    await waitFor(() => expect(api.post).toHaveBeenCalledWith('/members/me/notifications/n-1/read'))
    expect(api.post).not.toHaveBeenCalledWith('/members/me/notifications/n-2/read')
  })

  it('given a notification live event with an open conversation when the mark-read lookup fails then the badge still refreshes', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', {
      '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 2, totalCount: 2 },
      '/members/me/notifications?unreadOnly=true&page=1&pageSize=20': new ApiError(500, 'Server.Error', ''),
    })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadCount).toBe(2))

    act(() => result.current.setOpenConversationListing('l-1'))
    answer('get', {
      '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 4, totalCount: 4 },
      '/members/me/notifications?unreadOnly=true&page=1&pageSize=20': new ApiError(500, 'Server.Error', ''),
    })
    act(() => subscribers[0]!({ type: 'notification', conversationId: 'c-1' }))

    await waitFor(() => expect(result.current.unreadCount).toBe(4))
  })

  it('given a reconnected live event when fired then refreshes the count', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 1, totalCount: 1 } })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadCount).toBe(1))

    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 6, totalCount: 6 } })
    act(() => subscribers[0]!({ type: 'reconnected', conversationId: null }))

    await waitFor(() => expect(result.current.unreadCount).toBe(6))
  })

  it('given a message live event when fired then does not refresh (not a notification type)', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 1, totalCount: 1 } })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadCount).toBe(1))

    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 99, totalCount: 99 } })
    act(() => subscribers[0]!({ type: 'message', conversationId: 'c-1' }))

    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadCount).toBe(1)
  })

  it('given the api fails when loading then keeps the previous value (null)', async () => {
    answer('get', { '/members/me/notifications?page=1&pageSize=1': new ApiError(0, 'Network.Unreachable', '') })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT }) })

    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadCount).toBeNull()
  })

  it('given an AbortError on fetch when raised then is ignored and the previous value is kept', async () => {
    answer('get', { '/members/me/notifications?page=1&pageSize=1': new DOMException('aborted', 'AbortError') })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: STUDENT }) })

    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadCount).toBeNull()
  })

  it('given refresh called from a non-logged-in state then cancels in-flight and returns without fetching', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 1, totalCount: 1 } })

    const { result } = renderHook(() => useNotifications(), { wrapper: buildWrapper({ user: null, subscribers }) })

    // Refresh called while no user is logged in triggers the `if (!user)` branch that aborts the controller
    // and returns without issuing a request.
    act(() => result.current.refresh())
    await new Promise((resolve) => setTimeout(resolve, 10))

    expect(result.current.unreadCount).toBeNull()
  })

  it('given a route change within the throttle window when fired then the hook does NOT refetch', async () => {
    // Capture navigate so the test can change the pathname after the initial fetch.
    let doNavigate: ((to: string) => void) | null = null
    function NavigateCapture() {
      doNavigate = useNavigate() as unknown as (to: string) => void
      return null
    }

    answer('get', { '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 1, totalCount: 1 } })
    const liveState: LiveEventsState = { connected: true, subscribe: () => () => {} }

    const wrapper = ({ children }: { children: React.ReactNode }) => (
      <MemoryRouter initialEntries={['/a']}>
        <AuthContext.Provider value={authState(STUDENT)}>
          <LiveEventsContext.Provider value={liveState}>
            <Routes>
              <Route
                path="*"
                element={
                  <NotificationsProvider>
                    <NavigateCapture />
                    {children}
                  </NotificationsProvider>
                }
              />
            </Routes>
          </LiveEventsContext.Provider>
        </AuthContext.Provider>
      </MemoryRouter>
    )
    const { result } = renderHook(() => useNotifications(), { wrapper })
    await waitFor(() => expect(result.current.unreadCount).toBe(1))
    const callsBefore = vi.mocked(api.get).mock.calls.length

    // A navigation inside the throttle window reruns the effect but must NOT refetch.
    act(() => doNavigate!('/b'))
    await new Promise((resolve) => setTimeout(resolve, 20))

    expect(vi.mocked(api.get).mock.calls.length).toBe(callsBefore)
  })
})
