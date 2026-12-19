import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ConversationsSidebar } from './ConversationsSidebar'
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

describe('ConversationsSidebar', () => {
  it('when rendered then shows the conversations title and the search input', () => {
    renderPage(<ConversationsSidebar conversations={[conversation()]} activeId={undefined} currentUserId="me" search="" onSearchChange={vi.fn()} />)

    expect(screen.getByRole('heading', { name: t('messages.conversations') })).toBeVisible()
    expect(screen.getByRole('searchbox', { name: t('messages.searchPlaceholder') })).toBeVisible()
  })

  it('given conversations when rendered then lists each one', () => {
    renderPage(
      <ConversationsSidebar
        conversations={[conversation(), conversation({ id: 'c-2', listingTitle: 'Chimie' })]}
        activeId={undefined}
        currentUserId="me"
        search=""
        onSearchChange={vi.fn()}
      />,
    )

    expect(screen.getByText('Algebra')).toBeVisible()
    expect(screen.getByText('Chimie')).toBeVisible()
  })

  it('given no matches when rendered then shows the no matches text', () => {
    renderPage(<ConversationsSidebar conversations={[]} activeId={undefined} currentUserId="me" search="x" onSearchChange={vi.fn()} />)

    expect(screen.getByText(t('messages.noSearchResults'))).toBeVisible()
  })

  it('when the user types in the search field then calls onSearchChange', async () => {
    const onSearchChange = vi.fn()
    const { user } = renderPage(
      <ConversationsSidebar conversations={[conversation()]} activeId={undefined} currentUserId="me" search="" onSearchChange={onSearchChange} />,
    )

    await user.type(screen.getByRole('searchbox', { name: t('messages.searchPlaceholder') }), 'a')

    expect(onSearchChange).toHaveBeenCalled()
  })
})
