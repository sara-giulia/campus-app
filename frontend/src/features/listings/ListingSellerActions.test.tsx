import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ListingSellerActions } from './ListingSellerActions'
import type { ListingDetail } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))
vi.mock('./ConfirmSaleButton', () => ({
  ConfirmSaleButton: ({ onConfirmed }: { onConfirmed: () => void }) => <button onClick={onConfirmed}>mock-confirm</button>,
}))
vi.mock('./PickupQrDialog', () => ({
  PickupQrDialog: ({ reservationId, onClose }: { reservationId: string; onClose: () => void }) => (
    <div role="dialog" aria-label="mock-qr-dialog">
      <span>qr for {reservationId}</span>
      <button onClick={onClose}>mock-qr-close</button>
    </div>
  ),
}))

function listing(partial: Partial<ListingDetail> = {}): ListingDetail {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Manual',
    description: 'x',
    category: 'Textbook',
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

function render(overrides: Partial<React.ComponentProps<typeof ListingSellerActions>> = {}) {
  const onPromote = vi.fn()
  const onSaleConfirmed = vi.fn()
  const defaults: React.ComponentProps<typeof ListingSellerActions> = {
    listing: listing(),
    busy: null,
    onPromote,
    onSaleConfirmed,
  }
  return { onPromote, onSaleConfirmed, ...renderPage(<ListingSellerActions {...defaults} {...overrides} />) }
}

describe('ListingSellerActions', () => {
  it('given an active listing when promote is clicked then onPromote fires', async () => {
    const { user, onPromote } = render()

    await user.click(screen.getByRole('button', { name: t('myListings.promote') }))

    expect(onPromote).toHaveBeenCalledTimes(1)
  })

  it('given busy is promote when rendered then shows the promoting label', () => {
    render({ busy: 'promote' })

    expect(screen.getByRole('button', { name: t('myListings.promoting') })).toBeDisabled()
  })

  it('given a reserved listing when confirm fires then fetches the refreshed detail and bubbles it up', async () => {
    const refreshed = listing({ status: 'Sold' })
    answer('get', {
      '/members/me/listings': { items: [{ id: 'l-1', reservationId: 'r-1' }] },
      '/listings/l-1': refreshed,
    })
    const { user, onSaleConfirmed } = render({ listing: listing({ status: 'Reserved' }) })

    await user.click(screen.getByRole('button', { name: 'mock-confirm' }))

    expect(api.get).toHaveBeenCalledWith('/listings/l-1')
    expect(onSaleConfirmed).toHaveBeenCalledWith(refreshed)
  })

  it('given a reserved listing with an active reservation when "Show pickup QR" is clicked then opens the QR dialog', async () => {
    answer('get', { '/members/me/listings': { items: [{ id: 'l-1', reservationId: 'r-1' }] } })
    const { user } = render({ listing: listing({ status: 'Reserved' }) })

    await user.click(await screen.findByRole('button', { name: t('pickupQr.open') }))

    expect(screen.getByRole('dialog', { name: 'mock-qr-dialog' })).toBeVisible()
    expect(screen.getByText('qr for r-1')).toBeVisible()
  })

  it('given the QR dialog is open when the close button is pressed then the dialog disappears', async () => {
    answer('get', { '/members/me/listings': { items: [{ id: 'l-1', reservationId: 'r-1' }] } })
    const { user } = render({ listing: listing({ status: 'Reserved' }) })
    await user.click(await screen.findByRole('button', { name: t('pickupQr.open') }))

    await user.click(screen.getByRole('button', { name: 'mock-qr-close' }))

    expect(screen.queryByRole('dialog', { name: 'mock-qr-dialog' })).toBeNull()
  })

  it('given a reserved listing without an active reservation when rendered then the QR button is not shown', async () => {
    answer('get', { '/members/me/listings': { items: [] } })
    render({ listing: listing({ status: 'Reserved' }) })

    await screen.findByRole('button', { name: 'mock-confirm' })
    expect(screen.queryByRole('button', { name: t('pickupQr.open') })).toBeNull()
  })

  it('given the reservation lookup fails when rendered then the QR button stays hidden', async () => {
    answer('get', { '/members/me/listings': new Error('down') })
    render({ listing: listing({ status: 'Reserved' }) })

    await screen.findByRole('button', { name: 'mock-confirm' })
    expect(screen.queryByRole('button', { name: t('pickupQr.open') })).toBeNull()
  })

  it('given any status when rendered then the edit link is shown', () => {
    render()

    expect(screen.getByRole('link', { name: t('listingPage.edit') })).toHaveAttribute('href', '/my/listings/l-1/edit')
  })

  it('given a sold listing when rendered then no promote or confirm buttons are shown', () => {
    render({ listing: listing({ status: 'Sold' }) })

    expect(screen.queryByRole('button', { name: t('myListings.promote') })).toBeNull()
    expect(screen.queryByRole('button', { name: 'mock-confirm' })).toBeNull()
  })
})
