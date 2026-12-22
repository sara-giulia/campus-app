import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { OfferBubble } from './OfferBubble'
import type { Offer, OfferStatus } from './types'

function makeOffer(overrides: Partial<Offer> = {}): Offer {
  return {
    id: 'o-1',
    listingId: 'l-1',
    buyerId: 'buyer-1',
    sellerId: 'seller-1',
    proposedById: 'buyer-1',
    amount: 20,
    status: 'Pending' as OfferStatus,
    parentOfferId: null,
    createdAt: '2026-01-01T10:00:00Z',
    respondedAt: null,
    ...overrides,
  }
}

function open(offer: Offer, currentUserId: string | undefined, listingPrice: number | null, busy: string | null = null) {
  const onAccept = vi.fn()
  const onReject = vi.fn()
  const onWithdraw = vi.fn()
  const onCounter = vi.fn().mockResolvedValue(undefined)
  const result = renderPage(
    <OfferBubble
      offer={offer}
      currentUserId={currentUserId}
      listingPrice={listingPrice}
      busy={busy}
      onAccept={onAccept}
      onReject={onReject}
      onWithdraw={onWithdraw}
      onCounter={onCounter}
    />,
  )
  return { onAccept, onReject, onWithdraw, onCounter, ...result }
}

describe('OfferBubble', () => {
  it('given a pending offer not from me when rendered then shows accept reject and counter buttons', () => {
    open(makeOffer(), 'seller-1', 25)

    expect(screen.getByRole('button', { name: t('offers.card.accept') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('offers.card.reject') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('offers.card.counter') })).toBeVisible()
  })

  it('given my own pending offer when rendered then shows only the withdraw button', () => {
    open(makeOffer({ proposedById: 'buyer-1' }), 'buyer-1', 25)

    expect(screen.getByRole('button', { name: t('offers.card.withdraw') })).toBeVisible()
    expect(screen.queryByRole('button', { name: t('offers.card.accept') })).not.toBeInTheDocument()
  })

  it('when the user clicks accept then onAccept fires', async () => {
    const { user, onAccept } = open(makeOffer(), 'seller-1', 25)

    await user.click(screen.getByRole('button', { name: t('offers.card.accept') }))

    expect(onAccept).toHaveBeenCalled()
  })

  it('when the user clicks reject then onReject fires', async () => {
    const { user, onReject } = open(makeOffer(), 'seller-1', 25)

    await user.click(screen.getByRole('button', { name: t('offers.card.reject') }))

    expect(onReject).toHaveBeenCalled()
  })

  it('when the user clicks withdraw then onWithdraw fires', async () => {
    const { user, onWithdraw } = open(makeOffer({ proposedById: 'buyer-1' }), 'buyer-1', 25)

    await user.click(screen.getByRole('button', { name: t('offers.card.withdraw') }))

    expect(onWithdraw).toHaveBeenCalled()
  })

  it('when the user clicks counter then shows the counter form', async () => {
    const { user } = open(makeOffer(), 'seller-1', 25)

    await user.click(screen.getByRole('button', { name: t('offers.card.counter') }))

    expect(screen.getByText(t('offers.card.counterLabel'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('offers.card.counterSubmit') })).toBeVisible()
  })

  it('given a rejected offer when rendered then shows no action buttons', () => {
    open(makeOffer({ status: 'Rejected' }), 'seller-1', 25)

    expect(screen.queryByRole('button', { name: t('offers.card.accept') })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: t('offers.card.withdraw') })).not.toBeInTheDocument()
  })

  it('given a withdrawn offer when rendered then shows no action buttons', () => {
    open(makeOffer({ status: 'Withdrawn' }), 'buyer-1', 25)

    expect(screen.queryByRole('button', { name: t('offers.card.withdraw') })).not.toBeInTheDocument()
  })

  it('given a countered offer when rendered then shows no action buttons', () => {
    open(makeOffer({ status: 'Countered' }), 'seller-1', 25)

    expect(screen.queryByRole('button', { name: t('offers.card.accept') })).not.toBeInTheDocument()
  })

  it('given a visitor when rendered then shows no action buttons', () => {
    open(makeOffer(), undefined, 25)

    expect(screen.queryByRole('button', { name: t('offers.card.accept') })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: t('offers.card.withdraw') })).not.toBeInTheDocument()
  })

  it('given busy is accept when rendered then disables the other buttons', () => {
    open(makeOffer(), 'seller-1', 25, 'accept')

    expect(screen.getByRole('button', { name: t('offers.card.reject') })).toBeDisabled()
    expect(screen.getByRole('button', { name: t('offers.card.counter') })).toBeDisabled()
  })

  it('given a counter offer when rendered then shows the counter kind label', () => {
    open(makeOffer({ parentOfferId: 'o-parent', proposedById: 'seller-1' }), 'buyer-1', 25)

    expect(screen.getAllByText(t('offers.card.counter'))[0]).toBeVisible()
  })

  it('when the user submits a counter offer then onCounter fires and the counter form closes', async () => {
    const { user, onCounter } = open(makeOffer(), 'seller-1', 25)

    await user.click(screen.getByRole('button', { name: t('offers.card.counter') }))
    const amount = await screen.findByLabelText(t('offers.card.counterLabel'))
    await user.type(amount, '22')
    await user.click(screen.getByRole('button', { name: t('offers.card.counterSubmit') }))

    expect(onCounter).toHaveBeenCalledWith(22)
    // The form closes after the submit resolves.
    expect(screen.queryByLabelText(t('offers.card.counterLabel'))).not.toBeInTheDocument()
  })

  it('when the user cancels the counter form then it closes', async () => {
    const { user } = open(makeOffer(), 'seller-1', 25)

    await user.click(screen.getByRole('button', { name: t('offers.card.counter') }))
    await user.click(screen.getByRole('button', { name: t('offers.form.cancel') }))

    expect(screen.queryByLabelText(t('offers.card.counterLabel'))).not.toBeInTheDocument()
  })
})
