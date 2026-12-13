import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingBuyerActions } from './ListingBuyerActions'
import type { ListingDetail } from './types'

function listing(partial: Partial<ListingDetail> = {}): ListingDetail {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Casio',
    description: 'desc',
    category: 'Electronics',
    condition: 'Good',
    price: 100,
    status: 'Active',
    pickupPointId: null,
    customPickup: null,
    isPromoted: false,
    createdAt: '2026-01-01T00:00:00Z',
    ...partial,
  } as ListingDetail
}

function render(overrides: Partial<React.ComponentProps<typeof ListingBuyerActions>> = {}) {
  const handlers = {
    onReserve: vi.fn(),
    onToggleFavorite: vi.fn(),
    onMakeOffer: vi.fn().mockResolvedValue(undefined),
    onClearOfferError: vi.fn(),
    onSendMessage: vi.fn(),
    onReport: vi.fn(),
  }
  const defaults: React.ComponentProps<typeof ListingBuyerActions> = {
    listing: listing(),
    favorite: false,
    busy: null,
    offerError: null,
    ...handlers,
  }
  return { handlers, ...renderPage(<ListingBuyerActions {...defaults} {...overrides} />) }
}

describe('ListingBuyerActions', () => {
  it('given an active listing when reserve is clicked then onReserve fires', async () => {
    const { user, handlers } = render()

    await user.click(screen.getByRole('button', { name: t('listingPage.reserve') }))

    expect(handlers.onReserve).toHaveBeenCalledTimes(1)
  })

  it('given favorite is false when save is clicked then onToggleFavorite fires and the label shows "save"', async () => {
    const { user, handlers } = render({ favorite: false })

    expect(screen.getByRole('button', { name: t('listingPage.save') })).toBeVisible()
    await user.click(screen.getByRole('button', { name: t('listingPage.save') }))

    expect(handlers.onToggleFavorite).toHaveBeenCalledTimes(1)
  })

  it('given favorite is true when rendered then the button shows "saved"', () => {
    render({ favorite: true })

    expect(screen.getByRole('button', { name: t('listingPage.saved') })).toBeVisible()
  })

  it('given an active listing when the offer panel is toggled and submitted then onMakeOffer is called', async () => {
    const { user, handlers } = render()

    await user.click(screen.getByRole('button', { name: t('offers.panel.make') }))
    await user.type(screen.getByLabelText(t('offers.panel.howMuch')), '80')
    await user.click(screen.getByRole('button', { name: t('offers.panel.submit') }))

    expect(handlers.onMakeOffer).toHaveBeenCalledWith(80)
  })

  it('given an offer error when rendered with the panel open then shows it', async () => {
    const { user } = render({ offerError: 'too low' })

    await user.click(screen.getByRole('button', { name: t('offers.panel.make') }))

    expect(screen.getByText('too low')).toBeVisible()
  })

  it('given the offer panel when cancel is clicked then it closes', async () => {
    const { user, handlers } = render()

    await user.click(screen.getByRole('button', { name: t('offers.panel.make') }))
    const cancels = screen.getAllByRole('button', { name: t('offers.form.cancel') })
    await user.click(cancels[0]!)

    expect(handlers.onClearOfferError).toHaveBeenCalled()
  })

  it('given a message written when submitted then onSendMessage fires with the text', async () => {
    const { user, handlers } = render()

    await user.type(screen.getByLabelText(t('listingPage.writeToSeller')), 'Salut!')
    await user.click(screen.getByRole('button', { name: t('listingPage.sendMessage') }))

    expect(handlers.onSendMessage).toHaveBeenCalledWith('Salut!')
  })

  it('given an empty message when rendered then the send button is disabled', () => {
    render()

    expect(screen.getByRole('button', { name: t('listingPage.sendMessage') })).toBeDisabled()
  })

  it('given the report link is clicked then the reason textarea is shown; cancel hides it', async () => {
    const { user } = render()

    await user.click(screen.getByRole('button', { name: t('listingPage.report') }))
    expect(screen.getByLabelText(t('listingPage.reportWhy'))).toBeVisible()

    await user.click(screen.getByRole('button', { name: t('listingPage.cancelReport') }))
    expect(screen.queryByLabelText(t('listingPage.reportWhy'))).toBeNull()
  })

  it('given a report reason when submitted then onReport fires with the reason', async () => {
    const { user, handlers } = render()

    await user.click(screen.getByRole('button', { name: t('listingPage.report') }))
    await user.type(screen.getByLabelText(t('listingPage.reportWhy')), 'spam')
    await user.click(screen.getByRole('button', { name: t('listingPage.sendReport') }))

    expect(handlers.onReport).toHaveBeenCalledWith('spam')
  })

  it('given a reserved listing when rendered then the reserve and make-offer buttons are hidden', () => {
    render({ listing: listing({ status: 'Reserved' }) })

    expect(screen.queryByRole('button', { name: t('listingPage.reserve') })).toBeNull()
    expect(screen.queryByRole('button', { name: t('offers.panel.make') })).toBeNull()
    expect(screen.getByLabelText(t('listingPage.writeToSeller'))).toBeVisible()
  })
})
