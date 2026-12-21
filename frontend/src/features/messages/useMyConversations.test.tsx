import { act, renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { LiveEventsContext, type LiveEventsState } from '../live/LiveEventsContext'
import type { LiveEvent } from '../live/liveEvents'
import type { MyConversationItem } from './types'
import { useMyConversations } from './useMyConversations'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function conversation(overrides: Partial<MyConversationItem> = {}): MyConversationItem {
  return {
    id: 'c-1',
    listingId: 'l-1',
    listingTitle: 'Algebra',
    otherMemberId: 'u-2',
    otherMemberName: 'Ana',
    otherMemberAvatarUrl: null,
    lastMessage: 'Salut',
    lastMessageAt: '2026-01-01T10:00:00Z',
    lastMessageSenderId: 'u-2',
    lastMessageIsSuspicious: false,
    messageCount: 1,
    unreadCount: 0,
    ...overrides,
  }
}

function withLive(subscribers: ((e: LiveEvent) => void)[] = []) {
  const state: LiveEventsState = {
    connected: true,
    subscribe: (cb) => {
      subscribers.push(cb)
      return () => subscribers.splice(subscribers.indexOf(cb), 1)
    },
  }
  return ({ children }: { children: React.ReactNode }) => <LiveEventsContext.Provider value={state}>{children}</LiveEventsContext.Provider>
}

describe('useMyConversations', () => {
  it('when called then loads the conversations', async () => {
    answer('get', { '/members/me/conversations': { items: [conversation()], count: 1 } })
    const { result } = renderHook(() => useMyConversations(), { wrapper: withLive() })

    await waitFor(() => expect(result.current.data?.count).toBe(1))
  })

  it('given a search term when typed then filters by name or listing title', async () => {
    answer('get', {
      '/members/me/conversations': {
        items: [
          conversation({ id: 'c-1', otherMemberName: 'Ana', listingTitle: 'Algebra' }),
          conversation({ id: 'c-2', otherMemberName: 'Bianca', listingTitle: 'Fizica' }),
        ],
        count: 2,
      },
    })
    const { result } = renderHook(() => useMyConversations(), { wrapper: withLive() })
    await waitFor(() => expect(result.current.data?.count).toBe(2))

    act(() => result.current.setSearch('ana'))

    expect(result.current.filtered).toHaveLength(1)
    expect(result.current.filtered[0]!.id).toBe('c-1')
  })

  it('given an empty search when used then returns every item', async () => {
    answer('get', { '/members/me/conversations': { items: [conversation()], count: 1 } })
    const { result } = renderHook(() => useMyConversations(), { wrapper: withLive() })
    await waitFor(() => expect(result.current.data?.count).toBe(1))

    act(() => result.current.setSearch('  '))

    expect(result.current.filtered).toHaveLength(1)
  })

  it('given a message live event when fired then reloads the list', async () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    answer('get', { '/members/me/conversations': { items: [conversation()], count: 1 } })
    const { result } = renderHook(() => useMyConversations(), { wrapper: withLive(subscribers) })
    await waitFor(() => expect(result.current.data?.count).toBe(1))

    answer('get', { '/members/me/conversations': { items: [conversation(), conversation({ id: 'c-2' })], count: 2 } })
    act(() => subscribers[0]?.({ type: 'message' } as LiveEvent))

    await waitFor(() => expect(result.current.data?.count).toBe(2))
  })

  it('given the api fails when called then surfaces the error', async () => {
    answer('get', { '/members/me/conversations': new ApiError(0, 'Network.Unreachable', '') })
    const { result } = renderHook(() => useMyConversations(), { wrapper: withLive() })

    await waitFor(() => expect(result.current.error).not.toBeNull())
  })
})
