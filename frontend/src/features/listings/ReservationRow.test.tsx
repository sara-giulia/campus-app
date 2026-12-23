import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ReservationRow } from './ReservationRow'
import type { MyReservationItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

// Stub ReviewForm so it can call its callbacks without hitting the real review slice.
vi.mock('../reviews/ReviewForm', () => ({
  ReviewForm: ({ onCancel, onReviewed }: { onCancel: () => void; onReviewed: () => void }) => (
    <div>
      <button type="button" onClick={onCancel}>
        stub-cancel
      </button>
      <button type="button" onClick={onReviewed}>
        stub-reviewed
      </button>
    </div>
  ),
}))

function reservation(partial: Partial<MyReservationItem> = {}): MyReservationItem {
  return {
    reservationId: 'r-1',
    listingId: 'l-1',
    listingTitle: 'Algebra',
    price: 50,
    agreedPrice: null,
    status: 'Active',
    createdAt: '2026-01-01T10:00:00Z',
    expiresAt: '2026-01-02T10:00:00Z',
    reviewed: false,
    ...partial,
  } as MyReservationItem
}

function open(partial: Partial<Parameters<typeof ReservationRow>[0]> = {}) {
  const base = {
    reservation: reservation(),
    cancellingId: null as string | null,
    rowError: null as string | null,
    reviewingId: null as string | null,
    onAskCancel: vi.fn(),
    onStartReview: vi.fn(),
    onCancelReview: vi.fn(),
    onReviewed: vi.fn(),
    ...partial,
  }
  answer('get', { '/listings/l-1/photos': { items: [], count: 0 } })
  return { ...renderPage(<ReservationRow {...base} />), props: base }
}

describe('ReservationRow', () => {
  it('given a reservation with a negotiated agreedPrice when rendered then shows both prices', () => {
    open({ reservation: reservation({ agreedPrice: 30, price: 50 }) })
    expect(screen.getByText(/30/)).toBeVisible()
  })

  it('given rowError when rendered then shows it in an inline alert', () => {
    open({ rowError: 'network down' })
    expect(screen.getByText('network down')).toBeVisible()
  })

  it('given a completed and already reviewed reservation when rendered then shows the reviewSent badge', () => {
    open({ reservation: reservation({ status: 'Completed', reviewed: true }) })
    expect(screen.getByText(t('myReservations.reviewSent'))).toBeVisible()
  })

  it('given reviewing when the stub review form sends reviewed then onReviewed is called with the id', async () => {
    const onReviewed = vi.fn()
    const { user } = open({
      reservation: reservation({ status: 'Completed', reviewed: false }),
      reviewingId: 'r-1',
      onReviewed,
    })
    await user.click(screen.getByRole('button', { name: 'stub-reviewed' }))
    expect(onReviewed).toHaveBeenCalledWith('r-1')
  })

  it('given reviewing when the stub review form cancels then onCancelReview is called', async () => {
    const onCancelReview = vi.fn()
    const { user } = open({
      reservation: reservation({ status: 'Completed' }),
      reviewingId: 'r-1',
      onCancelReview,
    })
    await user.click(screen.getByRole('button', { name: 'stub-cancel' }))
    expect(onCancelReview).toHaveBeenCalled()
  })

  it('given cancelling when rendered then shows the cancelling label and disables the button', () => {
    open({ cancellingId: 'r-1' })
    expect(screen.getByRole('button', { name: t('myReservations.cancelling') })).toBeDisabled()
  })

  it('when the user clicks review then onStartReview is called with the reservation id', async () => {
    const onStartReview = vi.fn()
    const { user } = open({ reservation: reservation({ status: 'Completed', reviewed: false }), onStartReview })
    await user.click(screen.getByRole('button', { name: t('myReservations.review') }))
    expect(onStartReview).toHaveBeenCalledWith('r-1')
  })
})
