import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingSoldBuyerCard } from './ListingSoldBuyerCard'
import type { ListingDetail, MyReservationItem } from './types'

vi.mock('../reviews/ReviewForm', () => ({
  ReviewForm: ({ onReviewed, onCancel }: { onReviewed: () => void; onCancel: () => void }) => (
    <div>
      <button onClick={onReviewed}>mock-reviewed</button>
      <button onClick={onCancel}>mock-cancel</button>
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
    status: 'Sold',
    pickupPointId: null,
    customPickup: null,
    isPromoted: false,
    createdAt: '2026-01-01T00:00:00Z',
    ...partial,
  } as ListingDetail
}

function purchase(partial: Partial<MyReservationItem> = {}): MyReservationItem {
  return {
    id: 'r-1',
    listingId: 'l-1',
    price: 100,
    agreedPrice: null,
    reviewed: false,
    ...partial,
  } as MyReservationItem
}

function render(overrides: Partial<React.ComponentProps<typeof ListingSoldBuyerCard>> = {}) {
  const onPurchaseChange = vi.fn()
  const onReviewSent = vi.fn()
  const defaults: React.ComponentProps<typeof ListingSoldBuyerCard> = {
    listing: listing(),
    purchase: purchase(),
    initialReviewing: false,
    onPurchaseChange,
    onReviewSent,
  }
  return { onPurchaseChange, onReviewSent, ...renderPage(<ListingSoldBuyerCard {...defaults} {...overrides} />) }
}

describe('ListingSoldBuyerCard', () => {
  it('given an agreed price when rendered then shows it', () => {
    render({ purchase: purchase({ price: 100, agreedPrice: 80 }) })

    expect(screen.getByText(/80/)).toBeVisible()
  })

  it('given no agreed price when rendered then shows the listing price', () => {
    render({ purchase: purchase({ price: 100, agreedPrice: null }) })

    expect(screen.getByText(/100/)).toBeVisible()
  })

  it('given not reviewed yet when leave-review is clicked then opens the form', async () => {
    const { user } = render()

    await user.click(screen.getByRole('button', { name: t('listingPage.leaveReview') }))

    expect(screen.getByText('mock-reviewed')).toBeVisible()
  })

  it('given initialReviewing is true when rendered then the form opens by default', () => {
    render({ initialReviewing: true })

    expect(screen.getByText('mock-reviewed')).toBeVisible()
  })

  it('given the form cancels then the leave-review button is shown again', async () => {
    const { user } = render({ initialReviewing: true })

    await user.click(screen.getByRole('button', { name: 'mock-cancel' }))

    expect(screen.getByRole('button', { name: t('listingPage.leaveReview') })).toBeVisible()
  })

  it('given a review is sent then fires both callbacks and marks the purchase', async () => {
    const { user, onPurchaseChange, onReviewSent } = render({ initialReviewing: true })

    await user.click(screen.getByRole('button', { name: 'mock-reviewed' }))

    expect(onPurchaseChange).toHaveBeenCalledWith(expect.objectContaining({ reviewed: true }))
    expect(onReviewSent).toHaveBeenCalledTimes(1)
  })

  it('given the purchase is already reviewed when rendered then shows the sent badge, no form', () => {
    render({ purchase: purchase({ reviewed: true }) })

    expect(screen.getByText(t('myReservations.reviewSent'))).toBeVisible()
    expect(screen.queryByRole('button', { name: t('listingPage.leaveReview') })).toBeNull()
  })
})
