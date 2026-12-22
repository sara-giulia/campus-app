import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ConfirmSaleButton } from './ConfirmSaleButton'

vi.mock('../../api/client', () => import('../../test/apiClient'))

beforeEach(() => {
  // jsdom does not implement <dialog>: set open so children are visible to testing-library.
  HTMLDialogElement.prototype.showModal = function () {
    this.open = true
  }
  HTMLDialogElement.prototype.close = function () {
    this.open = false
  }
})

function open(reservationId?: string | null) {
  const onConfirmed = vi.fn()
  return {
    onConfirmed,
    ...renderPage(<ConfirmSaleButton listingId="l-1" title="Algebra" reservationId={reservationId} onConfirmed={onConfirmed} />),
  }
}

describe('ConfirmSaleButton', () => {
  it('when rendered then shows the confirm sale button', () => {
    open()

    expect(screen.getByRole('button', { name: t('confirmSale.button') })).toBeVisible()
  })

  it('given a reservation id when the user confirms then calls the api and onConfirmed', async () => {
    answer('post', { '/listings/l-1/reservations/r-1/confirm': undefined })
    const { user, onConfirmed } = open('r-1')

    await user.click(screen.getByRole('button', { name: t('confirmSale.button') }))
    await user.click(screen.getByRole('button', { name: t('confirmSale.yes') }))

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/reservations/r-1/confirm')
    await vi.waitFor(() => expect(onConfirmed).toHaveBeenCalled())
  })

  it('given no reservation is looked up when found then uses the my listings endpoint', async () => {
    answer('get', { '/members/me/listings': { items: [{ id: 'l-1', reservationId: 'r-9' }] } })
    answer('post', { '/listings/l-1/reservations/r-9/confirm': undefined })
    const { user } = open(undefined)

    await user.click(screen.getByRole('button', { name: t('confirmSale.button') }))
    await user.click(screen.getByRole('button', { name: t('confirmSale.yes') }))

    await vi.waitFor(() => {
      expect(api.post).toHaveBeenCalledWith('/listings/l-1/reservations/r-9/confirm')
    })
  })

  it('given the my listings lookup has no reservation when called then shows the no reservation error', async () => {
    answer('get', { '/members/me/listings': { items: [] } })
    const { user } = open(undefined)

    await user.click(screen.getByRole('button', { name: t('confirmSale.button') }))
    await user.click(screen.getByRole('button', { name: t('confirmSale.yes') }))

    expect(await screen.findByText(t('confirmSale.noReservation'))).toBeVisible()
  })

  it('given a known error when confirming then shows its message', async () => {
    answer('post', { '/listings/l-1/reservations/r-1/confirm': new ApiError(400, 'Reservation.Expired', '') })
    const { user } = open('r-1')

    await user.click(screen.getByRole('button', { name: t('confirmSale.button') }))
    await user.click(screen.getByRole('button', { name: t('confirmSale.yes') }))

    expect(await screen.findByText(t('confirmSale.error.Expired'))).toBeVisible()
  })

  it('when the user cancels then closes the dialog', async () => {
    const { user } = open('r-1')

    await user.click(screen.getByRole('button', { name: t('confirmSale.button') }))
    await user.click(screen.getByRole('button', { name: t('confirmSale.cancel') }))

    expect(screen.queryByRole('button', { name: t('confirmSale.yes') })).not.toBeInTheDocument()
  })

  it('given onConfirmed throws after the api succeeds then shows the error next to the button (dialog closed)', async () => {
    answer('post', { '/listings/l-1/reservations/r-1/confirm': undefined })
    const onConfirmed = vi.fn().mockRejectedValue(new Error('post-hook boom'))
    const { user } = {
      user: (await import('@testing-library/user-event')).default.setup(),
      ...renderPage(<ConfirmSaleButton listingId="l-1" title="Algebra" reservationId="r-1" onConfirmed={onConfirmed} />),
    }

    await user.click(screen.getByRole('button', { name: t('confirmSale.button') }))
    await user.click(screen.getByRole('button', { name: t('confirmSale.yes') }))

    // The dialog closed after setAsking(false) ran, but the caught onConfirmed error is now shown
    // outside the dialog via the "!asking && error" alert.
    expect(await screen.findByRole('alert')).toBeVisible()
    expect(screen.queryByRole('button', { name: t('confirmSale.yes') })).not.toBeInTheDocument()
  })
})
