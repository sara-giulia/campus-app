import { renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { answer, api } from '../../test/apiClient'
import { useConversation } from './useConversation'
import type { ConversationDetail } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const liveEventListener: { fn: ((event: { type: string; conversationId: string | null }) => void) | null } = { fn: null }
const refreshUnread = vi.fn()
const setOpenConversationListing = vi.fn()
let liveConnected = true

vi.mock('../live/LiveEventsContext', () => ({
  useLiveEvents: (listener: (event: { type: string; conversationId: string | null }) => void) => {
    liveEventListener.fn = listener
    return liveConnected
  },
}))

vi.mock('../notifications/NotificationsContext', () => ({
  useNotifications: () => ({ unreadCount: 0, refresh: vi.fn(), setOpenConversationListing }),
}))

vi.mock('./UnreadMessagesContext', () => ({
  useUnreadMessages: () => ({ unreadMessages: 0, refresh: refreshUnread }),
}))

function conversation(partial: Partial<ConversationDetail> = {}): ConversationDetail {
  return {
    id: 'c-1',
    listingId: 'l-1',
    listingTitle: 'Manual',
    listingPrice: 100,
    listingStatus: 'Active',
    sellerId: 's-1',
    sellerName: 'Sel',
    buyerId: 'b-1',
    buyerName: 'Buy',
    sellerAvatarUrl: null,
    buyerAvatarUrl: null,
    createdAt: '2026-01-01T00:00:00Z',
    messages: [],
    offers: [],
    unreadCount: 0,
    ...partial,
  }
}

beforeEach(() => {
  liveConnected = true
  liveEventListener.fn = null
  refreshUnread.mockReset()
  setOpenConversationListing.mockReset()
})

describe('useConversation', () => {
  it('given the api answers when the hook mounts then returns the conversation', async () => {
    answer('get', { '/conversations/c-1': conversation() })

    const { result } = renderHook(() => useConversation('c-1'))

    await waitFor(() => expect(result.current.conversation?.id).toBe('c-1'))
  })

  it('given unreadCount > 0 when the conversation loads then posts the read endpoint and refreshes unread', async () => {
    answer('get', { '/conversations/c-1': conversation({ unreadCount: 2 }) })
    vi.mocked(api.post).mockResolvedValue(undefined)

    renderHook(() => useConversation('c-1'))

    await waitFor(() => expect(api.post).toHaveBeenCalledWith('/conversations/c-1/read', undefined, expect.any(Object)))
    await waitFor(() => expect(refreshUnread).toHaveBeenCalled())
  })

  it('given /read fails when called then swallows the error quietly', async () => {
    answer('get', { '/conversations/c-1': conversation({ unreadCount: 1 }) })
    vi.mocked(api.post).mockRejectedValue(new Error('down'))

    const { result } = renderHook(() => useConversation('c-1'))

    await waitFor(() => expect(result.current.conversation?.id).toBe('c-1'))
    // No loadError set because the GET succeeded; the failed POST is intentionally silent.
    expect(result.current.loadError).toBeNull()
  })

  it('given the api aborts the fetch when unmounted then stays silent', async () => {
    answer('get', { '/conversations/c-1': new DOMException('aborted', 'AbortError') })

    const { result } = renderHook(() => useConversation('c-1'))

    await new Promise((r) => setTimeout(r, 20))
    expect(result.current.loadError).toBeNull()
  })

  it('given a message live event for this conversation when fired then triggers a reload', async () => {
    answer('get', { '/conversations/c-1': conversation() })

    renderHook(() => useConversation('c-1'))

    await waitFor(() => expect(liveEventListener.fn).not.toBeNull())
    const callsBefore = vi.mocked(api.get).mock.calls.length
    liveEventListener.fn!({ type: 'message', conversationId: 'c-1' })
    await waitFor(() => expect(vi.mocked(api.get).mock.calls.length).toBeGreaterThan(callsBefore))
  })

  it('given a notification live event when fired then triggers a reload', async () => {
    answer('get', { '/conversations/c-1': conversation() })

    renderHook(() => useConversation('c-1'))

    await waitFor(() => expect(liveEventListener.fn).not.toBeNull())
    const callsBefore = vi.mocked(api.get).mock.calls.length
    liveEventListener.fn!({ type: 'notification', conversationId: null })
    await waitFor(() => expect(vi.mocked(api.get).mock.calls.length).toBeGreaterThan(callsBefore))
  })

  it('given a message event for a different conversation when fired then does not reload', async () => {
    answer('get', { '/conversations/c-1': conversation() })

    renderHook(() => useConversation('c-1'))

    await waitFor(() => expect(liveEventListener.fn).not.toBeNull())
    const callsBefore = vi.mocked(api.get).mock.calls.length
    liveEventListener.fn!({ type: 'message', conversationId: 'c-other' })
    await new Promise((r) => setTimeout(r, 20))
    expect(vi.mocked(api.get).mock.calls.length).toBe(callsBefore)
  })

  it('given the live stream is disconnected when mounted then polls every 5 s', async () => {
    liveConnected = false
    vi.useFakeTimers({ shouldAdvanceTime: true })
    answer('get', { '/conversations/c-1': conversation() })

    renderHook(() => useConversation('c-1'))

    await vi.waitFor(() => expect(api.get).toHaveBeenCalled())
    const calls = vi.mocked(api.get).mock.calls.length
    await vi.advanceTimersByTimeAsync(5200)
    expect(vi.mocked(api.get).mock.calls.length).toBeGreaterThan(calls)
    vi.useRealTimers()
  })
})
