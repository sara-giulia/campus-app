import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingSummary } from './ListingSummary'
import type { ListingDetail, ListingTranslation } from './types'
import type { PublicProfile } from './publicTypes'

function listing(partial: Partial<ListingDetail> = {}): ListingDetail {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Casio',
    description: 'Un calculator',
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

function seller(partial: Partial<PublicProfile> = {}): PublicProfile {
  return {
    id: 's-1',
    name: 'Ana',
    avatarUrl: null,
    averageRating: 4.5,
    reviewCount: 3,
    ...partial,
  } as PublicProfile
}

function render(overrides: Partial<React.ComponentProps<typeof ListingSummary>> = {}) {
  const handlers = {
    onShowOriginal: vi.fn(),
    onShowTranslation: vi.fn(),
    onTranslate: vi.fn(),
    onShare: vi.fn(),
  }
  const defaults: React.ComponentProps<typeof ListingSummary> = {
    listing: listing(),
    title: 'Casio',
    categoryLabel: 'Electronice',
    seller: seller(),
    translation: null,
    translated: false,
    translating: false,
    translationError: null,
    notice: null,
    actionError: null,
    shareBusy: false,
    ...handlers,
  }
  return { handlers, ...renderPage(<ListingSummary {...defaults} {...overrides} />) }
}

describe('ListingSummary', () => {
  it('given a listing with a price when rendered then shows the badges, title and price', () => {
    render()

    expect(screen.getByText('Casio')).toBeVisible()
    expect(screen.getByText('Electronice')).toBeVisible()
    expect(screen.getByText(/100/)).toBeVisible()
  })

  it('given status is Reserved when rendered then shows the status badge', () => {
    render({ listing: listing({ status: 'Reserved' }) })

    expect(screen.getByText('Rezervat')).toBeVisible()
  })

  it('given a seller with multiple reviews when rendered then shows the review count', () => {
    render({ seller: seller({ averageRating: 4.2, reviewCount: 5 }) })

    expect(screen.getByText(t('listingPage.reviews', { rating: '4.2', count: 5 }))).toBeVisible()
  })

  it('given a seller with one review when rendered then shows the singular text', () => {
    render({ seller: seller({ averageRating: 5, reviewCount: 1 }) })

    expect(screen.getByText(t('listingPage.reviewsOne', { rating: '5.0' }))).toBeVisible()
  })

  it('given no reviews when rendered then shows the no-reviews text', () => {
    render({ seller: seller({ averageRating: null, reviewCount: 0 }) })

    expect(screen.getByText(t('listingPage.noReviews'))).toBeVisible()
  })

  it('given a non-original translation when the translate button is clicked then onTranslate fires', async () => {
    const { user, handlers } = render({
      translation: { title: 'Casio', description: 'x', isOriginal: false } as unknown as React.ComponentProps<typeof ListingSummary>['translation'],
    })

    await user.click(screen.getByRole('button', { name: t('listingPage.translate') }))

    expect(handlers.onTranslate).toHaveBeenCalledTimes(1)
  })

  it('given a translation shown when the show-original button is clicked then onShowOriginal fires', async () => {
    const trans = { title: 'Calculator', description: 'x', isOriginal: false } as unknown as ListingTranslation
    const { user, handlers } = render({ translation: trans, translated: true })

    await user.click(screen.getByRole('button', { name: t('listingPage.showOriginal') }))

    expect(handlers.onShowOriginal).toHaveBeenCalledTimes(1)
  })

  it('given a translationError when rendered then shows it', () => {
    render({ translationError: 'translation failed' })

    expect(screen.getByText('translation failed')).toBeVisible()
  })

  it('given a notice when rendered then shows a success alert', () => {
    render({ notice: 'Shared!' })

    expect(screen.getByText('Shared!')).toBeVisible()
  })

  it('given an actionError when rendered then shows an error alert', () => {
    render({ actionError: 'oops' })

    expect(screen.getByText('oops')).toBeVisible()
  })

  it('given share is clicked then onShare fires', async () => {
    const { user, handlers } = render()

    await user.click(screen.getByRole('button', { name: t('listingPage.share') }))

    expect(handlers.onShare).toHaveBeenCalledTimes(1)
  })

  it('given a translation flagged as original when rendered then no translate controls are shown', () => {
    render({ translation: { title: 'Casio', description: 'x', isOriginal: true } as unknown as ListingTranslation })

    expect(screen.queryByRole('button', { name: t('listingPage.translate') })).toBeNull()
  })

  it('given language is en and a translation exists when rendered then shows the show-translation button', () => {
    const trans = { title: 'Casio EN', description: 'x', isOriginal: false } as unknown as ListingTranslation
    renderPage(
      <ListingSummary
        listing={listing()}
        title="Casio"
        categoryLabel="Electronics"
        seller={null}
        translation={trans}
        translated={false}
        translating={false}
        translationError={null}
        notice={null}
        actionError={null}
        shareBusy={false}
        onShowOriginal={vi.fn()}
        onShowTranslation={vi.fn()}
        onTranslate={vi.fn()}
        onShare={vi.fn()}
      />,
      { language: 'en' },
    )

    expect(screen.getByRole('button', { name: t('listingPage.showTranslation') })).toBeVisible()
  })

  it('given language is en and the translated view is active when rendered then the back button uses the English label', () => {
    const trans = { title: 'Casio EN', description: 'x', isOriginal: false } as unknown as ListingTranslation
    renderPage(
      <ListingSummary
        listing={listing()}
        title="Casio EN"
        categoryLabel="Electronics"
        seller={null}
        translation={trans}
        translated
        translating={false}
        translationError={null}
        notice={null}
        actionError={null}
        shareBusy={false}
        onShowOriginal={vi.fn()}
        onShowTranslation={vi.fn()}
        onTranslate={vi.fn()}
        onShare={vi.fn()}
      />,
      { language: 'en' },
    )

    expect(screen.getByRole('button', { name: t('listingPage.showOriginalEn') })).toBeVisible()
  })
})
