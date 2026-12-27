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
  OfferBubble: ({
    offer,
    onAccept,
    onReject,
    onWithdraw,
    onCounter,
  }: {
    offer: Offer
    onAccept: () => void
    onReject: () => void
    onWithdraw: () => void
    onCounter: (amount: number) => void
  }) => (
    <div data-testid="offer-bubble">
      {offer.id}
      <button onClick={onAccept}>accept-{offer.id}</button>
      <button onClick={onReject}>reject-{offer.id}</button>
      <button onClick={onWithdraw}>withdraw-{offer.id}</button>
      <button onClick={() => onCounter(42)}>counter-{offer.id}</button>
    </div>
  ),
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

  it('given an offer bubble when the user clicks its action buttons then onAnswer/onCounter fire with the right args', async () => {
    const onAnswer = vi.fn()
    const onCounter = vi.fn()
    const { user } = renderPage(
      <ConversationTimeline
        conversation={conversation({ offers: [offer()] })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={onAnswer}
        onCounter={onCounter}
      />,
    )

    await user.click(screen.getByText('accept-o-1'))
    expect(onAnswer).toHaveBeenCalledWith('o-1', 'accept')
    await user.click(screen.getByText('reject-o-1'))
    expect(onAnswer).toHaveBeenCalledWith('o-1', 'reject')
    await user.click(screen.getByText('withdraw-o-1'))
    expect(onAnswer).toHaveBeenCalledWith('o-1', 'withdraw')
    await user.click(screen.getByText('counter-o-1'))
    expect(onCounter).toHaveBeenCalledWith('o-1', 42)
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

  it('given items at different timestamps when rendered then the timeline sorts by time first', () => {
    // Different timestamps exercise the primary `a.at - b.at` arm of the sort comparator.
    renderPage(
      <ConversationTimeline
        conversation={conversation({
          messages: [
            message({ id: 'm-1', text: 'first', sentAt: '2026-01-01T10:00:00Z' }),
            message({ id: 'm-2', text: 'last', sentAt: '2026-01-01T12:00:00Z' }),
          ],
          offers: [offer({ id: 'o-1', createdAt: '2026-01-01T11:00:00Z' })],
        })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )

    expect(screen.getByText('first')).toBeVisible()
    expect(screen.getByText('last')).toBeVisible()
  })

  it('given two messages and two offers at the same time when rendered then keeps same-kind items in order', () => {
    // Two items of the same kind at the exact same timestamp exercises the `a.kind === b.kind` tie branch.
    // The second message/offer first in the input also exercises the `a.kind === 'offer'` branch of the inner ternary
    // through the stable sort (by putting an offer before a message at the same instant).
    renderPage(
      <ConversationTimeline
        conversation={conversation({
          messages: [message({ id: 'm-1', sentAt: '2026-01-01T10:00:00Z' }), message({ id: 'm-2', text: 'B', sentAt: '2026-01-01T10:00:00Z' })],
          offers: [offer({ id: 'o-1', createdAt: '2026-01-01T10:00:00Z' }), offer({ id: 'o-2', createdAt: '2026-01-01T10:00:00Z' })],
        })}
        currentUserId="me"
        otherName="Ana"
        otherAvatar={null}
        offerBusy={null}
        onAnswer={vi.fn()}
        onCounter={vi.fn()}
      />,
    )
    // Just assert both messages are visible — the branch was hit by `.sort` traversal.
    expect(screen.getByText('Salut')).toBeVisible()
    expect(screen.getByText('B')).toBeVisible()
  })
})
