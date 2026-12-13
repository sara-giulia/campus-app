import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { MyListingsSections } from './MyListingsSections'
import type { MyListingItem } from './myListings'

function listing(id: string, partial: Partial<MyListingItem> = {}): MyListingItem {
  return {
    id,
    sellerId: 's-1',
    title: id,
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

const renderRow = (l: MyListingItem) => <div key={l.id} data-testid={`row-${l.id}`}>{l.title}</div>

function render(items: MyListingItem[], page = 1, onPageChange = vi.fn()) {
  return { onPageChange, ...renderPage(<MyListingsSections items={items} page={page} onPageChange={onPageChange} renderRow={renderRow} />) }
}

describe('MyListingsSections', () => {
  it('given no items when rendered then shows the empty state with a publish action', () => {
    render([])

    expect(screen.getByText(t('myListings.emptyTitle'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('myListings.emptyAction') })).toBeVisible()
  })

  it('given only drafts when rendered then shows the drafts section, not the sold section', () => {
    render([listing('d-1', { status: 'Draft' })])

    expect(screen.getByRole('region', { name: t('myListings.draftsTitle', { count: 1 }) })).toBeVisible()
    expect(screen.queryByRole('region', { name: t('myListings.soldTitle', { count: 1 }) })).toBeNull()
  })

  it('given no published listings when rendered then shows the published-empty hint', () => {
    render([listing('d-1', { status: 'Draft' })])

    expect(screen.getByText(t('myListings.publishedEmpty'))).toBeVisible()
  })

  it('given published listings when rendered then paginates them at 10 per page', () => {
    const items = Array.from({ length: 12 }, (_, i) => listing(`a-${i}`, { status: 'Active' }))

    render(items, 1)

    expect(screen.getAllByTestId(/row-a-/)).toHaveLength(10)
  })

  it('given a page beyond the total pages when rendered then clamps to the last page', () => {
    const items = Array.from({ length: 12 }, (_, i) => listing(`a-${i}`, { status: 'Active' }))

    render(items, 99)

    expect(screen.getAllByTestId(/row-a-/)).toHaveLength(2)
  })

  it('given sold listings when rendered then shows the sold section at the bottom', () => {
    render([
      listing('a-1', { status: 'Active' }),
      listing('s-1', { status: 'Sold' }),
    ])

    expect(screen.getByRole('region', { name: t('myListings.soldTitle', { count: 1 }) })).toBeVisible()
  })

  it('given the published list when the pagination is clicked then onPageChange fires', async () => {
    const items = Array.from({ length: 12 }, (_, i) => listing(`a-${i}`, { status: 'Active' }))
    const { user, onPageChange } = render(items, 1)

    await user.click(screen.getByRole('button', { name: /2/ }))

    expect(onPageChange).toHaveBeenCalledWith(2)
  })
})
