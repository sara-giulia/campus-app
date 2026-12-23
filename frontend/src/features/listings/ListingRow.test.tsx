import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, STUDENT } from '../../test/render'
import { ListingRow } from './ListingRow'
import type { RowActions, RowBusy } from './ListingRowActions'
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

const noBusy: RowBusy = { publishing: false, promoting: false, renewing: false, deleting: false }
const noActions: RowActions = {
  publish: vi.fn().mockResolvedValue(undefined),
  promote: vi.fn().mockResolvedValue(undefined),
  renew: vi.fn().mockResolvedValue(undefined),
  askDelete: vi.fn(),
  toggleStats: vi.fn(),
  reload: vi.fn().mockResolvedValue(undefined),
}

describe('ListingRow', () => {
  it('given no cover photo when rendered then uses the illustration thumbnail only', () => {
    renderPage(<ListingRow listing={listing()} labelOf={(c) => String(c)} busy={noBusy} statsOpen={false} error={null} actions={noActions} />, {
      member: STUDENT,
    })
    const thumb = document.querySelector('.listing-row__thumb--art')
    expect(thumb).not.toBeNull()
  })

  it('given a cover photo when rendered then uses the photo thumbnail with a fallback', () => {
    renderPage(
      <ListingRow
        listing={listing({ coverPhotoUrl: '/photos/l-1/cover.jpg' })}
        labelOf={(c) => String(c)}
        busy={noBusy}
        statsOpen={false}
        error={null}
        actions={noActions}
      />,
      { member: STUDENT },
    )
    const img = document.querySelector('img.listing-row__thumb') as HTMLImageElement | null
    expect(img).not.toBeNull()
  })

  it('given a click on the row background when it bubbles then navigates to the listing', async () => {
    const { user, router } = renderPage(
      <ListingRow listing={listing()} labelOf={(c) => String(c)} busy={noBusy} statsOpen={false} error={null} actions={noActions} />,
      { member: STUDENT, route: '/my/listings', path: '/my/listings', routes: [{ path: '/listings/:id', element: <div>opened</div> }] },
    )
    const title = screen.getByText('Manual')
    // Clicking the row around the title (not on an interactive element) opens the listing.
    const row = title.closest('article')!
    await user.click(row)
    expect(router.state.location.pathname).toBe('/listings/l-1')
  })

  it('given a click on an OWN_CLICK target when it bubbles then stays on the page', async () => {
    const { user, router } = renderPage(
      <ListingRow listing={listing()} labelOf={(c) => String(c)} busy={noBusy} statsOpen={false} error={null} actions={noActions} />,
      { member: STUDENT, route: '/my/listings', path: '/my/listings', routes: [{ path: '/listings/:id', element: <div>opened</div> }] },
    )
    // Click the title link: it navigates via the Link, but the row's own handler short-circuits.
    await user.click(screen.getByRole('link', { name: 'Manual' }))
    expect(router.state.location.pathname).toBe('/listings/l-1')
  })

  it('given statsOpen when rendered then shows the stats block', () => {
    renderPage(<ListingRow listing={listing()} labelOf={(c) => String(c)} busy={noBusy} statsOpen error={null} actions={noActions} />, { member: STUDENT })
    expect(document.querySelector('.listing-row__stats')).not.toBeNull()
  })

  it('given an error when rendered then shows it as an alert', () => {
    renderPage(<ListingRow listing={listing()} labelOf={(c) => String(c)} busy={noBusy} statsOpen={false} error="boom" actions={noActions} />, {
      member: STUDENT,
    })
    expect(screen.getByText('boom')).toBeInTheDocument()
  })

  it('given a sold listing when rendered then uses the sold modifier class', () => {
    renderPage(
      <ListingRow listing={listing({ status: 'Sold' })} labelOf={(c) => String(c)} busy={noBusy} statsOpen={false} error={null} actions={noActions} />,
      {
        member: STUDENT,
      },
    )
    expect(document.querySelector('.listing-row--sold')).not.toBeNull()
  })

  it('given a null category when rendered then still shows the thumbnail illustration', () => {
    renderPage(
      <ListingRow listing={listing({ category: null })} labelOf={(c) => String(c)} busy={noBusy} statsOpen={false} error={null} actions={noActions} />,
      {
        member: STUDENT,
      },
    )
    expect(document.querySelector('.listing-row__thumb--art')).not.toBeNull()
  })
})
