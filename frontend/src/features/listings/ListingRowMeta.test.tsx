import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { formatDate } from '../../i18n/format'
import { renderPage, t } from '../../test/render'
import { ListingRowMeta } from './ListingRowMeta'
import type { MyListingItem } from './myListings'

function listing(partial: Partial<MyListingItem> = {}): MyListingItem {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Manual',
    category: 'Textbook',
    condition: 'Good',
    price: 50,
    status: 'Active',
    createdAt: '2026-01-01T00:00:00Z',
    expiresAt: null,
    reservedPrice: null,
    reservationId: null,
    reservedByMemberId: null,
    reservedByName: null,
    reservationConversationId: null,
    coverPhotoUrl: null,
    promotedUntil: null,
    ...partial,
  }
}

const label = (c: 'Textbook' | 'Electronics' | 'Notes' | 'LabEquipment' | 'Other') => `Cat:${c}`

function render(partial: Partial<MyListingItem> = {}) {
  return renderPage(<ListingRowMeta listing={listing(partial)} labelOf={label} />)
}

describe('ListingRowMeta', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-06-01T00:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('given an active listing with a category and price when rendered then shows them', () => {
    render({ category: 'Textbook', price: 100 })

    expect(screen.getByText('Cat:Textbook')).toBeInTheDocument()
    expect(screen.getByText('100 RON')).toBeInTheDocument()
  })

  it('given a draft with missing fields when rendered then shows the missing-fields summary', () => {
    render({ status: 'Draft', category: null, condition: null, price: null })

    expect(screen.getByText(/Lipsește/)).toBeInTheDocument()
  })

  it('given a reserved listing with a different reserved price when rendered then shows it', () => {
    render({ status: 'Reserved', price: 100, reservedPrice: 80 })

    expect(screen.getByText(/80 RON/)).toBeInTheDocument()
  })

  it('given a reservation with a conversation id when rendered then shows a link to messages', () => {
    render({
      status: 'Reserved',
      reservedByName: 'Buyer',
      reservationConversationId: 'c-1',
    })

    expect(screen.getByRole('link', { name: 'Buyer' })).toHaveAttribute('href', '/messages/c-1')
  })

  it('given a reservation without a conversation id when rendered then shows the buyer as plain text', () => {
    render({
      status: 'Reserved',
      reservedByName: 'Anon',
      reservationConversationId: null,
    })

    expect(screen.getByText('Anon').tagName).toBe('STRONG')
  })

  it('given an active listing with a future expiry when rendered then shows the expiry text', () => {
    render({ status: 'Active', expiresAt: '2026-06-02T00:00:00Z' })

    expect(screen.getByText(t('myListings.expiresTomorrow'))).toBeInTheDocument()
  })

  it('given a promoted listing when rendered then shows the promoted-until badge', () => {
    render({ promotedUntil: '2026-07-01T00:00:00Z' })

    expect(screen.getByText(/Promovat până la/)).toBeInTheDocument()
  })

  it('given a promotion until a future date when rendered then the badge shows that date', () => {
    render({ promotedUntil: '2026-07-01T00:00:00Z' })

    expect(screen.getByText(t('myListings.promotedUntil', { date: formatDate('2026-07-01T00:00:00Z', { day: '2-digit', month: 'short' }) }))).toBeVisible()
  })

  it.each([
    { name: 'no promotion', promotedUntil: null },
    { name: 'a promotion that ended', promotedUntil: '2026-05-01T00:00:00Z' },
  ])('given $name when rendered then no promoted badge is shown', ({ promotedUntil }) => {
    const promotedPrefix = t('myListings.promotedUntil', { date: '' })

    render({ promotedUntil })

    expect(screen.queryByText((text) => text.startsWith(promotedPrefix))).not.toBeInTheDocument()
  })
})
