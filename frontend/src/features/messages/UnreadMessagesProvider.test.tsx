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
import { useUnreadMessages } from './UnreadMessagesContext'
import { UnreadMessagesProvider } from './UnreadMessagesProvider'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const STUDENT: CurrentUser = { id: '11111111-1111-1111-1111-111111111111', email: 's@c.test', role: 'Student' }

function authState(user: CurrentUser | null): AuthState {
  return { user, login: vi.fn(), googleSignIn: vi.fn(), verifyTwoFactorCode: vi.fn(), logout: vi.fn() }
}

function buildWrapper(options: { user: CurrentUser | null; path?: string; subscribers?: ((e: LiveEvent) => void)[] }) {
  const subs = options.subscribers ?? []
  const liveState: LiveEventsState = {
    connected: true,
    subscribe: (cb) => {
      subs.push(cb)
      return () => subs.splice(subs.indexOf(cb), 1)
    },
  }
  return ({ children }: { children: React.ReactNode }) => (
    <MemoryRouter initialEntries={[options.path ?? '/']}>
      <AuthContext.Provider value={authState(options.user)}>
        <LiveEventsContext.Provider value={liveState}>
          <Routes>
            <Route path="*" element={<UnreadMessagesProvider>{children}</UnreadMessagesProvider>} />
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

describe('UnreadMessagesProvider', () => {
  it('given no logged-in user when mounted then exposes null and does not refresh', async () => {
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 7 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: null }) })

    expect(result.current.unreadMessages).toBeNull()
  })

  it('given a logged-in user when mounted then fetches the unread count', async () => {
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 3 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT }) })

    await waitFor(() => expect(result.current.unreadMessages).toBe(3))
  })

  it('given refresh when called then forces a new fetch', async () => {
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 1 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT }) })
    await waitFor(() => expect(result.current.unreadMessages).toBe(1))

    answer('get', { '/members/me/conversations/unread': { unreadMessages: 4 } })
    act(() => result.current.refresh())

    await waitFor(() => expect(result.current.unreadMessages).toBe(4))
  })

  it('given a message live event for another conversation when fired then refreshes the count', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 1 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT, subscribers, path: '/messages/c-9' }) })
    await waitFor(() => expect(result.current.unreadMessages).toBe(1))

    answer('get', { '/members/me/conversations/unread': { unreadMessages: 2 } })
    act(() => subscribers[0]!({ type: 'message', conversationId: 'c-1' }))

    await waitFor(() => expect(result.current.unreadMessages).toBe(2))
  })

  it('given a message live event for the open conversation when fired then does not refresh', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 1 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT, subscribers, path: '/messages/c-1' }) })
    await waitFor(() => expect(result.current.unreadMessages).toBe(1))

    answer('get', { '/members/me/conversations/unread': { unreadMessages: 99 } })
    act(() => subscribers[0]!({ type: 'message', conversationId: 'c-1' }))

    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadMessages).toBe(1)
  })

  it('given a read live event when fired then refreshes the count', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 1 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadMessages).toBe(1))

    answer('get', { '/members/me/conversations/unread': { unreadMessages: 0 } })
    act(() => subscribers[0]!({ type: 'read', conversationId: null }))

    await waitFor(() => expect(result.current.unreadMessages).toBe(0))
  })

  it('given a reconnected live event when fired then refreshes the count', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 2 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadMessages).toBe(2))

    answer('get', { '/members/me/conversations/unread': { unreadMessages: 5 } })
    act(() => subscribers[0]!({ type: 'reconnected', conversationId: null }))

    await waitFor(() => expect(result.current.unreadMessages).toBe(5))
  })

  it('given the api fails when loading then keeps the previous number', async () => {
    answer('get', { '/members/me/conversations/unread': new ApiError(0, 'Network.Unreachable', '') })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT }) })
    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadMessages).toBeNull()
  })

  it('given refresh called while no user is logged in then aborts and returns without a fetch', async () => {
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 7 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: null }) })

    act(() => result.current.refresh())
    await new Promise((resolve) => setTimeout(resolve, 10))
    expect(result.current.unreadMessages).toBeNull()
  })

  it('given the api aborts the request when loading then the previous value is kept and no error is set', async () => {
    answer('get', { '/members/me/conversations/unread': new DOMException('aborted', 'AbortError') })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT }) })

    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadMessages).toBeNull()
  })

  it('given a ping live event when fired then does not refresh', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/conversations/unread': { unreadMessages: 1 } })

    const { result } = renderHook(() => useUnreadMessages(), { wrapper: buildWrapper({ user: STUDENT, subscribers }) })
    await waitFor(() => expect(result.current.unreadMessages).toBe(1))

    answer('get', { '/members/me/conversations/unread': { unreadMessages: 99 } })
    act(() => subscribers[0]!({ type: 'ping', conversationId: null }))

    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.unreadMessages).toBe(1)
  })

  it('given a route change within the throttle window when fired then the hook does NOT refetch', async () => {
    let doNavigate: ((to: string) => void) | null = null
    function NavigateCapture() {
      doNavigate = useNavigate() as unknown as (to: string) => void
      return null
    }

    answer('get', { '/members/me/conversations/unread': { unreadMessages: 1 } })
    const liveState: LiveEventsState = { connected: true, subscribe: () => () => {} }

    const wrapper = ({ children }: { children: React.ReactNode }) => (
      <MemoryRouter initialEntries={['/a']}>
        <AuthContext.Provider value={authState(STUDENT)}>
          <LiveEventsContext.Provider value={liveState}>
            <Routes>
              <Route
                path="*"
                element={
                  <UnreadMessagesProvider>
                    <NavigateCapture />
                    {children}
                  </UnreadMessagesProvider>
                }
              />
            </Routes>
          </LiveEventsContext.Provider>
        </AuthContext.Provider>
      </MemoryRouter>
    )
    const { result } = renderHook(() => useUnreadMessages(), { wrapper })
    await waitFor(() => expect(result.current.unreadMessages).toBe(1))
    const callsBefore = vi.mocked(api.get).mock.calls.length

    act(() => doNavigate!('/b'))
    await new Promise((resolve) => setTimeout(resolve, 20))

    expect(vi.mocked(api.get).mock.calls.length).toBe(callsBefore)
  })
})
