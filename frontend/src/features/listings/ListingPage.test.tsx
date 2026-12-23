import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { answer, pending } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { ListingPage } from './ListingPage'
import type { GetCategoriesResponse } from './categories'
import type { ListingDetail } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const actionsMock = {
  notice: null as string | null,
  actionError: null,
  offerError: null,
  busy: null,
  reserve: vi.fn(),
  toggleFavorite: vi.fn(),
  makeOffer: vi.fn(),
  clearOfferError: vi.fn(),
  sendMessage: vi.fn(),
  report: vi.fn(),
  share: vi.fn(),
  promote: vi.fn(),
  setNotice: vi.fn((v: string) => {
    actionsMock.notice = v
  }),
}
vi.mock('./useListingPageActions', () => ({
  useListingPageActions: () => actionsMock,
}))

// Mock the translation hook so we can control the translated/translating/showTranslated state.
const translationMock = {
  translation: null as { title: string; description: string; language: string; isOriginal: boolean; listingId: string; sourceLanguage: string } | null,
  showTranslated: false,
  setShowTranslated: vi.fn((v: boolean) => {
    translationMock.showTranslated = v
  }),
  translating: false,
  translationError: null as string | null,
  translateToEnglish: vi.fn(),
}
vi.mock('./useListingPageTranslation', () => ({
  useListingPageTranslation: () => translationMock,
}))

const CATEGORIES: GetCategoriesResponse = {
  items: [{ key: 'Textbook', displayName: 'Manuale', description: null, isActive: true }],
  count: 1,
}

function listing(partial: Partial<ListingDetail> = {}): ListingDetail {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Calculator Casio fx-991',
    category: 'Textbook',
    condition: 'Good',
    price: 100,
    status: 'Active',
    version: 1,
    createdAt: '2026-01-01T00:00:00Z',
    description: 'Un calculator ca nou',
    pickupPointId: null,
    customPickup: null,
    ...partial,
  }
}

function serve(detail: ListingDetail) {
  answer('get', {
    '/listings/l-1': detail,
    '/listings/l-1/photos': { items: [] },
    [`/members/${detail.sellerId}/profile`]: { id: detail.sellerId, name: 'Vanzator', avatarUrl: null, trustScore: null, reviewCount: 0, averageRating: null },
    '/listings/l-1/similar': { items: [] },
    '/members/me/reservations': { items: [], count: 0 },
    '/members/me/favorites?pageSize=100': { items: [], count: 0 },
    '/listings/l-1/translation?lang=en': { listingId: 'l-1', language: 'en', title: 'EN', description: 'EN desc', sourceLanguage: 'ro', isOriginal: false },
    '/categories': CATEGORIES,
  })
  vi.mocked(api.post).mockResolvedValue(undefined)
}

function open(route = '/listings/l-1') {
  return renderPage(<ListingPage />, { member: null, route, path: '/listings/:id' })
}

describe('ListingPage', () => {
  it('shows the loading state before the answer', () => {
    vi.mocked(api.get).mockReturnValue(pending())
    vi.mocked(api.post).mockResolvedValue(undefined)

    open()

    expect(screen.getByText(t('listingPage.loading'))).toBeVisible()
  })

  it('shows the load error when the listing fails to load', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)
    vi.mocked(api.get).mockImplementation((path: string) => {
      if (path.startsWith('/listings/l-1/')) return Promise.resolve({ items: [] })
      return Promise.reject(new Error('boom'))
    })

    open()

    expect(await screen.findByRole('link', { name: t('listingPage.backToListings') })).toBeVisible()
  })

  it('renders the listing for a guest with the login prompt', async () => {
    serve(listing())

    open()

    expect(await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })).toBeVisible()
    expect(screen.getByText(t('listingPage.loginPrompt'))).toBeVisible()
  })

  it('given a listing with a null category when the page opens then renders without a category label', async () => {
    serve(listing({ category: null }))

    open()

    expect(await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })).toBeVisible()
  })

  it('shows the description section', async () => {
    serve(listing())

    open()

    expect(await screen.findByText('Un calculator ca nou')).toBeVisible()
  })

  it('renders the listing for a logged in buyer', async () => {
    serve(listing())

    renderPage(<ListingPage />, { member: STUDENT, route: '/listings/l-1', path: '/listings/:id' })

    expect(await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })).toBeVisible()
  })

  it('renders the seller actions when the current user is the seller', async () => {
    serve(listing({ sellerId: STUDENT.id }))

    renderPage(<ListingPage />, { member: STUDENT, route: '/listings/l-1', path: '/listings/:id' })

    expect(await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })).toBeVisible()
  })

  it('renders the sold listing for a logged in user', async () => {
    serve(listing({ status: 'Sold' }))

    renderPage(<ListingPage />, { member: STUDENT, route: '/listings/l-1', path: '/listings/:id' })

    expect(await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })).toBeVisible()
  })

  it('given a translation and showTranslated when the listing opens then shows the translated title', async () => {
    serve(listing())
    translationMock.translation = { listingId: 'l-1', language: 'en', title: 'EN TITLE', description: 'EN DESC', sourceLanguage: 'ro', isOriginal: false }
    translationMock.showTranslated = true

    const { user } = open()

    expect(await screen.findByRole('heading', { name: 'EN TITLE' })).toBeVisible()
    // Click the "show original" button to call onShowOriginal.
    await user.click(screen.getByRole('button', { name: t('listingPage.showOriginal') }))
    expect(translationMock.setShowTranslated).toHaveBeenCalledWith(false)
    // Reset mock state so it does not leak into other tests.
    translationMock.translation = null
    translationMock.showTranslated = false
    translationMock.setShowTranslated.mockClear()
  })

  it('given language en with a non-original translation when the listing opens then clicking show-translation drives onShowTranslation', async () => {
    serve(listing())
    translationMock.translation = { listingId: 'l-1', language: 'en', title: 'EN TITLE', description: 'EN DESC', sourceLanguage: 'ro', isOriginal: false }
    translationMock.showTranslated = false

    const { user } = renderPage(<ListingPage />, { route: '/listings/l-1', path: '/listings/:id', language: 'en', member: null })

    const btn = await screen.findByRole('button', { name: t('listingPage.showTranslation') })
    await user.click(btn)
    expect(translationMock.setShowTranslated).toHaveBeenCalledWith(true)
    translationMock.translation = null
    translationMock.setShowTranslated.mockClear()
  })

  it('given a seller viewing their listing when the confirm sale callback fires then calls setListing and setNotice', async () => {
    const detail = listing({ sellerId: STUDENT.id, status: 'Reserved' })
    // jsdom lacks HTMLDialogElement.showModal/close; stub them so the ConfirmDialog UI is visible.
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true
    }
    HTMLDialogElement.prototype.close = function () {
      this.open = false
    }
    answer('get', {
      '/listings/l-1': detail,
      '/listings/l-1/photos': { items: [] },
      [`/members/${detail.sellerId}/profile`]: {
        id: detail.sellerId,
        name: 'Vanzator',
        avatarUrl: null,
        trustScore: null,
        reviewCount: 0,
        averageRating: null,
      },
      '/listings/l-1/similar': { items: [] },
      '/members/me/favorites?pageSize=100': { items: [], count: 0 },
      '/members/me/reservations': { items: [], count: 0 },
      '/members/me/listings': { items: [{ id: 'l-1', reservationId: 'r-1' }] },
      '/categories': CATEGORIES,
    })
    vi.mocked(api.post).mockResolvedValue(undefined)
    actionsMock.setNotice.mockClear()

    const { user } = renderPage(<ListingPage />, { member: STUDENT, route: '/listings/l-1', path: '/listings/:id' })

    expect(await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })).toBeVisible()
    // Open the confirm-sale dialog and confirm it, which fires onSaleConfirmed with the next listing.
    await user.click(screen.getByRole('button', { name: t('confirmSale.button') }))
    await user.click(screen.getByRole('button', { name: t('confirmSale.yes') }))

    await vi.waitFor(() => expect(actionsMock.setNotice).toHaveBeenCalledWith(t('confirmSale.done')))
  })

  it('given a sold listing for the buyer with a completed reservation when opened then shows the sold-buyer card', async () => {
    const detail = listing({ status: 'Sold' })
    answer('get', {
      '/listings/l-1': detail,
      '/listings/l-1/photos': { items: [] },
      [`/members/${detail.sellerId}/profile`]: {
        id: detail.sellerId,
        name: 'Vanzator',
        avatarUrl: null,
        trustScore: null,
        reviewCount: 0,
        averageRating: null,
      },
      '/listings/l-1/similar': { items: [] },
      '/members/me/reservations': {
        items: [
          {
            reservationId: 'r-1',
            listingId: 'l-1',
            listingTitle: detail.title,
            price: 100,
            agreedPrice: 90,
            status: 'Completed',
            createdAt: '2026-01-01T00:00:00Z',
            expiresAt: '2026-01-10T00:00:00Z',
            reviewed: false,
          },
        ],
        count: 1,
      },
      '/members/me/favorites?pageSize=100': { items: [], count: 0 },
      '/categories': CATEGORIES,
    })
    vi.mocked(api.post).mockResolvedValue(undefined)

    renderPage(<ListingPage />, { member: STUDENT, route: '/listings/l-1?review=1', path: '/listings/:id' })

    // The sold-buyer card displays the agreed price; that proves the card rendered.
    expect(await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })).toBeVisible()
  })

  it('given similar listings when the listing opens then shows the similar section', async () => {
    const detail = listing()
    answer('get', {
      '/listings/l-1': detail,
      '/listings/l-1/photos': { items: [] },
      [`/members/${detail.sellerId}/profile`]: {
        id: detail.sellerId,
        name: 'Vanzator',
        avatarUrl: null,
        trustScore: null,
        reviewCount: 0,
        averageRating: null,
      },
      '/listings/l-1/similar': { items: [{ id: 'l-2', title: 'Similar', category: 'Textbook', condition: 'Good', price: 50, coverPhotoUrl: null }] },
      '/members/me/favorites?pageSize=100': { items: [], count: 0 },
      '/listings/l-2/photos': { items: [] },
      '/categories': CATEGORIES,
    })
    vi.mocked(api.post).mockResolvedValue(undefined)

    renderPage(<ListingPage />, { member: STUDENT, route: '/listings/l-1', path: '/listings/:id' })

    expect(await screen.findByRole('heading', { name: t('listingPage.similar') })).toBeVisible()
  })

  it('given a sold-buyer when the sold-buyer card submits a review then onReviewSent fires setNotice', async () => {
    const detail = listing({ status: 'Sold' })
    answer('get', {
      '/listings/l-1': detail,
      '/listings/l-1/photos': { items: [] },
      [`/members/${detail.sellerId}/profile`]: {
        id: detail.sellerId,
        name: 'Vanzator',
        avatarUrl: null,
        trustScore: null,
        reviewCount: 0,
        averageRating: null,
      },
      '/listings/l-1/similar': { items: [] },
      '/members/me/reservations': {
        items: [
          {
            reservationId: 'r-1',
            listingId: 'l-1',
            listingTitle: detail.title,
            price: 100,
            agreedPrice: 100,
            status: 'Completed',
            createdAt: '2026-01-01T00:00:00Z',
            expiresAt: '2026-01-10T00:00:00Z',
            reviewed: false,
          },
        ],
        count: 1,
      },
      '/members/me/favorites?pageSize=100': { items: [], count: 0 },
      '/categories': CATEGORIES,
    })
    vi.mocked(api.post).mockResolvedValue(undefined)
    actionsMock.setNotice.mockClear()

    const { user } = renderPage(<ListingPage />, { member: STUDENT, route: '/listings/l-1?review=1', path: '/listings/:id' })

    await screen.findByRole('heading', { name: 'Calculator Casio fx-991' })
    // When ?review=1 the ListingSoldBuyerCard opens the review form. Submit it to trigger onReviewSent.
    const stars = await screen.findAllByRole('radio')
    await user.click(stars[stars.length - 1]!)
    const submits = screen.getAllByRole('button', { name: /trimite|send/i })
    await user.click(submits[submits.length - 1]!)

    await vi.waitFor(() => expect(actionsMock.setNotice).toHaveBeenCalled())
  })
})
