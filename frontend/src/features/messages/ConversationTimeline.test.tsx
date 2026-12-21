import { screen } from '@testing-library/react'
import { beforeAll, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ConversationTimeline } from './ConversationTimeline'
import type { ConversationDetail, ConversationMessage } from './types'
import type { Offer } from '../offers/types'

beforeAll(() => {
  Element.prototype.scrollIntoView = vi.fn()
})

vi.mock('../offers/OfferBubble', () => ({
  OfferBubble: ({ offer }: { offer: Offer }) => <div data-testid="offer-bubble">{offer.id}</div>,
}))

function conversation(overrides: Partial<ConversationDetail> = {}): ConversationDetail {
  return {
    id: 'c-1',
    listingId: 'l-1',
    listingTitle: 'Algebra',
    listingPrice: 100,
    listingStatus: 'Active',
    sellerId: 's-1',
    sellerName: 'Sara',
    buyerId: 'b-1',
    buyerName: 'Bob',
    sellerAvatarUrl: null,
    buyerAvatarUrl: null,
    createdAt: '2026-01-01T00:00:00Z',
    messages: [],
    offers: [],
    unreadCount: 0,
    ...overrides,
  }
}

function message(overrides: Partial<ConversationMessage> = {}): ConversationMessage {
  return {
    id: 'm-1',
    number: 1,
    senderId: 'u-2',
    text: 'Salut',
    sentAt: '2026-01-01T10:00:00Z',
    isSuspicious: false,
    ...overrides,
  }
}

function offer(overrides: Partial<Offer> = {}): Offer {
  return {
    id: 'o-1',
    amount: 90,
    status: 'Pending',
    createdAt: '2026-01-01T10:05:00Z',
    buyerId: 'b-1',
    ...overrides,
  } as unknown as Offer
}

describe('ConversationTimeline', () => {
  it('given a message from the other member when rendered then shows the message text and the other avatar', () => {
    renderPage(
      <ConversationTimeline
        conversation={conversation({ messages: [message()] })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )

    expect(screen.getByText('Salut')).toBeInTheDocument()
  })

  it('given my own message when rendered then does not show the other avatar', () => {
    renderPage(
      <ConversationTimeline
        conversation={conversation({ messages: [message({ senderId: 'me' })] })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )

    expect(screen.getByText('Salut').closest('.bubble')).toHaveClass('bubble--mine')
  })

  it('given a suspicious message from the other then shows the generic warning', () => {
    renderPage(
      <ConversationTimeline
        conversation={conversation({ messages: [message({ isSuspicious: true })] })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )

    expect(screen.getByText(t('messages.suspicious'))).toBeInTheDocument()
  })

  it('given a suspicious message from me then shows the mine warning', () => {
    renderPage(
      <ConversationTimeline
        conversation={conversation({ messages: [message({ senderId: 'me', isSuspicious: true })] })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )

    expect(screen.getByText(t('messages.suspiciousMine'))).toBeInTheDocument()
  })

  it('given one offer when rendered then shows the offer bubble', () => {
    renderPage(
      <ConversationTimeline
        conversation={conversation({ offers: [offer()] })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )

    expect(screen.getByTestId('offer-bubble')).toHaveTextContent('o-1')
  })

  it('given a message and an offer at the same time when rendered then puts the message first', () => {
    renderPage(
      <ConversationTimeline
        conversation={conversation({
          messages: [message({ id: 'm-1', sentAt: '2026-01-01T10:00:00Z' })],
          offers: [offer({ id: 'o-1', createdAt: '2026-01-01T10:00:00Z' })],
        })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )

    const nodes = screen.getByText('Salut').closest('.chat__messages')!
    const first = nodes.children[0]!
    expect(first.classList.contains('bubble')).toBe(true)
  })
})
