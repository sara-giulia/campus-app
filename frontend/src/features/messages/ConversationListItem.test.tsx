import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ConversationListItem } from './ConversationListItem'
import type { MyConversationItem } from './types'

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

function open(c: MyConversationItem, options: { isActive?: boolean; currentUserId?: string } = {}) {
  return renderPage(
    <ul>
      <ConversationListItem conversation={c} isActive={options.isActive ?? false} currentUserId={options.currentUserId} />
    </ul>,
  )
}

describe('ConversationListItem', () => {
  it('given a conversation when rendered then links to the conversation and shows the other member name and last message', () => {
    open(conversation())

    expect(screen.getByRole('link')).toHaveAttribute('href', '/messages/c-1')
    expect(screen.getByText(/Ana/)).toBeVisible()
    expect(screen.getByText(/Salut/)).toBeVisible()
    expect(screen.getByText('Algebra')).toBeVisible()
  })

  it('given unread messages when rendered then shows the unread label', () => {
    open(conversation({ unreadCount: 3 }))

    expect(screen.getByText(t('messages.unread', { count: 3 }))).toBeVisible()
  })

  it('given the last message is mine when rendered then prefixes it with the you label', () => {
    open(conversation({ lastMessageSenderId: 'me' }), { currentUserId: 'me' })

    expect(screen.getByText(new RegExp(t('messages.you')))).toBeVisible()
  })

  it('given the last message is null when rendered then shows the offer preview', () => {
    open(conversation({ lastMessage: null }))

    expect(screen.getByText(t('messages.offerPreview'))).toBeVisible()
  })

  it('given a suspicious last message from the other member when rendered then shows the warning', () => {
    open(conversation({ lastMessageIsSuspicious: true }), { currentUserId: 'me' })

    expect(screen.getByText(new RegExp(t('messages.suspiciousShort')))).toBeVisible()
  })

  it('given a suspicious last message from me when rendered then does not show the warning', () => {
    open(conversation({ lastMessageIsSuspicious: true, lastMessageSenderId: 'me' }), { currentUserId: 'me' })

    expect(screen.queryByText(new RegExp(t('messages.suspiciousShort')))).not.toBeInTheDocument()
  })

  it('given isActive=true when rendered then the item gets the active class', () => {
    open(conversation(), { isActive: true })

    const link = screen.getByRole('link')
    expect(link.className).toContain('conv-item--active')
  })
})
