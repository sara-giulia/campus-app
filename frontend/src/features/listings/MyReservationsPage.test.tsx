import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { answer, pending } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { MyReservationsPage } from './MyReservationsPage'
import type { GetMyReservationsResponse, MyReservationItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function reservation(partial: Partial<MyReservationItem> = {}): MyReservationItem {
  return {
    reservationId: 'r-1',
    listingId: 'l-1',
    listingTitle: 'Calculator Casio',
    price: 100,
    agreedPrice: null,
    status: 'Active',
    createdAt: '2026-01-01T00:00:00Z',
    expiresAt: '2026-01-10T00:00:00Z',
    reviewed: false,
    ...partial,
  }
}

function serve(items: MyReservationItem[]) {
  const response: GetMyReservationsResponse = { items, count: items.length }
  answer('get', { '/members/me/reservations': response, '/listings/l-1/photos': { items: [] } })
}

function open() {
  return renderPage(<MyReservationsPage />, { member: STUDENT })
}

describe('MyReservationsPage', () => {
  beforeEach(() => {
    HTMLDialogElement.prototype.showModal = function () {
      this.setAttribute('open', '')
    }
    HTMLDialogElement.prototype.close = function () {
      this.removeAttribute('open')
    }
  })

  it('shows the loading state before the answer', () => {
    vi.mocked(api.get).mockReturnValue(pending())

    open()

    expect(screen.getByText(t('myReservations.loading'))).toBeVisible()
  })

  it('shows the load error when the API fails', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))

    open()

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('shows the empty state when there are no reservations', async () => {
    serve([])

    open()

    expect(await screen.findByText(t('myReservations.emptyTitle'))).toBeVisible()
    expect(screen.getByText(t('myReservations.emptyText'))).toBeVisible()
  })

  it('lists each reservation with its title', async () => {
    serve([reservation({ listingTitle: 'Manual de fizica' })])

    open()

    expect(await screen.findByRole('link', { name: 'Manual de fizica' })).toBeVisible()
  })

  it('opens the confirm dialog on cancel and cancels the reservation', async () => {
    serve([reservation()])
    vi.mocked(api.delete).mockResolvedValue(undefined)

    const { user } = open()
    await user.click(await screen.findByRole('button', { name: t('myReservations.cancel') }))

    const dialog = await screen.findByRole('dialog')
    expect(dialog).toBeVisible()

    const confirmButton = Array.from(dialog.querySelectorAll('button')).find((b) => b.textContent === t('myReservations.cancel'))!
    await user.click(confirmButton)
    expect(api.delete).toHaveBeenCalledWith('/listings/l-1/reservations/r-1')
  })

  it('closes the confirm dialog when cancel is chosen', async () => {
    serve([reservation()])

    const { user } = open()
    await user.click(await screen.findByRole('button', { name: t('myReservations.cancel') }))
    await user.click(screen.getByRole('button', { name: t('confirmDialog.cancel') }))

    expect(screen.queryByText(t('myReservations.confirmCancel', { title: 'Calculator Casio' }))).not.toBeInTheDocument()
  })

  it('opens the review form for a completed reservation', async () => {
    serve([reservation({ status: 'Completed', reviewed: false })])

    const { user } = open()
    await user.click(await screen.findByRole('button', { name: t('myReservations.review') }))

    expect(screen.queryAllByRole('button', { name: t('myReservations.review') })).toHaveLength(0)
  })

  it('given the review form is open when the buyer cancels then the review button returns', async () => {
    serve([reservation({ status: 'Completed', reviewed: false })])

    const { user } = open()
    await user.click(await screen.findByRole('button', { name: t('myReservations.review') }))
    // ReviewForm shows a Renunță / cancel button.
    const cancelReview = screen.getAllByRole('button', { name: /Renunță|Cancel/i })
    await user.click(cancelReview[0]!)

    expect(await screen.findByRole('button', { name: t('myReservations.review') })).toBeVisible()
  })

  it('given the review form submits when sent then marks the row as reviewed', async () => {
    serve([reservation({ status: 'Completed', reviewed: false })])
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { user } = open()
    await user.click(await screen.findByRole('button', { name: t('myReservations.review') }))
    // Give the review a rating and submit.
    const stars = screen.getAllByRole('radio')
    await user.click(stars[stars.length - 1]!)
    const submits = screen.getAllByRole('button', { name: /trimite|send/i })
    await user.click(submits[submits.length - 1]!)

    await vi.waitFor(() => {
      expect(screen.queryByText(t('myReservations.reviewSent'))).toBeTruthy()
    })
  })
})
