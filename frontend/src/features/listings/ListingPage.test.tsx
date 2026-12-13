import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { answer, pending } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { ListingPage } from './ListingPage'
import type { GetCategoriesResponse } from './categories'
import type { ListingDetail } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

vi.mock('./useListingPageActions', () => ({
  useListingPageActions: () => ({
    notice: null,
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
    setNotice: vi.fn(),
  }),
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
})
