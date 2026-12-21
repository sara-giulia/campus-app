import { screen } from '@testing-library/react'
import { beforeAll, describe, expect, it, vi } from 'vitest'

beforeAll(() => {
  Element.prototype.scrollIntoView = vi.fn()
})
import { api } from '../../api/client'
import { answer, pending } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { ConversationPane } from './ConversationPage'
import type { ConversationDetail } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const OTHER = { id: '33333333-3333-3333-3333-333333333333' }

function conversation(partial: Partial<ConversationDetail> = {}): ConversationDetail {
  return {
    id: 'c-1',
    listingId: 'l-1',
    listingTitle: 'Manual',
    listingPrice: 100,
    listingStatus: 'Active',
    sellerId: OTHER.id,
    sellerName: 'Vanzator',
    buyerId: STUDENT.id,
    buyerName: 'Student',
    sellerAvatarUrl: null,
    buyerAvatarUrl: null,
    createdAt: '2026-01-01T00:00:00Z',
    messages: [],
    offers: [],
    unreadCount: 0,
    ...partial,
  }
}

vi.mock('../live/LiveEventsContext', () => ({
  useLiveEvents: () => false,
}))

vi.mock('../notifications/NotificationsContext', () => ({
  useNotifications: () => ({
    unreadCount: 0,
    refresh: vi.fn(),
    setOpenConversationListing: vi.fn(),
  }),
}))

vi.mock('./UnreadMessagesContext', () => ({
  useUnreadMessages: () => ({ unreadMessages: 0, refresh: vi.fn() }),
}))

function open() {
  return renderPage(<ConversationPane id="c-1" />, { member: STUDENT, route: '/messages/c-1' })
}

describe('ConversationPage', () => {
  it('shows the loading state before the answer', () => {
    vi.mocked(api.get).mockReturnValue(pending())

    open()

    expect(screen.getByText(t('messages.loadingConversation'))).toBeVisible()
  })

  it('shows the load error and a link back to all messages', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))

    open()

    expect(await screen.findByRole('alert')).toBeVisible()
    expect(screen.getByRole('link', { name: t('messages.allMessages') })).toBeVisible()
  })

  it('renders the conversation with the other party name as buyer', async () => {
    answer('get', { '/conversations/c-1': conversation() })

    open()

    expect(await screen.findByText(/Manual/)).toBeVisible()
    expect(screen.getByText('Vanzator')).toBeVisible()
  })

  it('renders the conversation when the current user is the seller', async () => {
    answer('get', { '/conversations/c-1': conversation({ sellerId: STUDENT.id, buyerId: OTHER.id }) })

    open()

    expect(await screen.findByText('Student')).toBeVisible()
  })

  it('sends a message', async () => {
    answer('get', { '/conversations/c-1': conversation() })
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { user } = open()
    await screen.findByText(/Manual/)

    const inputs = screen.getAllByRole('textbox')
    const messageInput = inputs[inputs.length - 1]!
    await user.type(messageInput, 'Salut')
    await user.click(screen.getByRole('button', { name: t('messages.send') }))

    expect(api.post).toHaveBeenCalledWith('/conversations/c-1/messages', { text: 'Salut' })
  })

  it('shows the send error when the send call fails', async () => {
    answer('get', { '/conversations/c-1': conversation(), '/members/me/blocked': { items: [] } })
    vi.mocked(api.post).mockRejectedValue(new Error('boom'))

    const { user } = open()
    await screen.findByText(/Manual/)
    const inputs = screen.getAllByRole('textbox')
    const messageInput = inputs[inputs.length - 1]!
    await user.type(messageInput, 'Salut')
    await user.click(screen.getByRole('button', { name: t('messages.send') }))

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given a pending offer when the buyer looks at it then the offer button is blocked', async () => {
    answer('get', {
      '/conversations/c-1': conversation({
        offers: [{ id: 'o-1', amount: 50, status: 'Pending', createdAt: '2026-01-01T00:00:00Z', buyerId: STUDENT.id } as never],
      }),
    })

    open()
    await screen.findByText(/Manual/)

    expect(screen.getByRole('button', { name: t('offers.panel.make') })).toBeDisabled()
  })

  it('given the listing is no longer active when the buyer looks at it then the offer button is blocked', async () => {
    answer('get', { '/conversations/c-1': conversation({ listingStatus: 'Sold' }) })

    open()
    await screen.findByText(/Manual/)

    expect(screen.getByRole('button', { name: t('offers.panel.make') })).toBeDisabled()
  })
})
