import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { LiveEventsContext, type LiveEventsState } from '../live/LiveEventsContext'
import { renderPage, STUDENT, t } from '../../test/render'
import { MessagesPage } from './MessagesPage'
import type { MyConversationItem } from './types'
import { UnreadMessagesProvider } from './UnreadMessagesProvider'
import { NotificationsProvider } from '../notifications/NotificationsProvider'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const liveState: LiveEventsState = { connected: true, subscribe: () => () => {} }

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

function openMessages(route = '/messages') {
  return renderPage(
    <LiveEventsContext.Provider value={liveState}>
      <MessagesPage />
    </LiveEventsContext.Provider>,
    { route, path: '/messages', member: STUDENT },
  )
}

describe('MessagesPage', () => {
  it('given no conversations when the page opens then shows the empty state', async () => {
    answer('get', { '/members/me/conversations': { items: [], count: 0 } })

    openMessages()

    expect(await screen.findByText(t('messages.emptyTitle'))).toBeVisible()
  })

  it('given conversations when the page opens then shows the sidebar with the list', async () => {
    answer('get', { '/members/me/conversations': { items: [conversation()], count: 1 } })

    openMessages()

    expect(await screen.findByText('Algebra')).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { '/members/me/conversations': new ApiError(0, 'Network.Unreachable', '') })

    openMessages()

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given conversations and no id when the page opens then shows the page title', async () => {
    answer('get', { '/members/me/conversations': { items: [conversation()], count: 1 } })

    openMessages()

    expect(await screen.findByRole('heading', { name: t('messages.title') })).toBeVisible()
  })

  it('given an active conversation id in the URL when the page opens then renders the split layout with the conversation pane', async () => {
    answer('get', {
      '/members/me/conversations': { items: [conversation()], count: 1 },
      '/members/me/conversations/unread': { unreadMessages: 0 },
      '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 0, totalCount: 0 },
      '/conversations/c-1': {
        id: 'c-1',
        listingId: 'l-1',
        listingTitle: 'Algebra',
        listingPrice: 100,
        listingStatus: 'Active',
        sellerId: 'u-2',
        sellerName: 'Ana',
        buyerId: STUDENT.id,
        buyerName: 'Student',
        sellerAvatarUrl: null,
        buyerAvatarUrl: null,
        createdAt: '2026-01-01T00:00:00Z',
        messages: [],
        offers: [],
        unreadCount: 0,
      },
    })

    const { container } = renderPage(
      <LiveEventsContext.Provider value={liveState}>
        <UnreadMessagesProvider>
          <NotificationsProvider>
            <MessagesPage />
          </NotificationsProvider>
        </UnreadMessagesProvider>
      </LiveEventsContext.Provider>,
      { route: '/messages/c-1', path: '/messages/:id', member: STUDENT },
    )

    await screen.findByText('Algebra')
    expect(container.querySelector('.messages.messages--split')).not.toBeNull()
  })
})
