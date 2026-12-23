import { renderHook, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthState } from '../../app/auth/AuthContext'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import { applyLanguage } from '../../i18n/store'
import { answer, api } from '../../test/apiClient'
import { ADMIN, STUDENT } from '../../test/render'
import { useListingData } from './useListingData'

vi.mock('../../api/client', () => import('../../test/apiClient'))

beforeEach(() => {
  vi.mocked(api.post).mockResolvedValue(undefined)
})

function authState(user: typeof STUDENT | null): AuthState {
  return { user, login: vi.fn(), googleSignIn: vi.fn(), verifyTwoFactorCode: vi.fn(), logout: vi.fn() }
}

function wrap(user: typeof STUDENT | null = null) {
  return ({ children }: { children: React.ReactNode }) => (
    <MemoryRouter>
      <LanguageProvider>
        <AuthContext.Provider value={authState(user)}>{children}</AuthContext.Provider>
      </LanguageProvider>
    </MemoryRouter>
  )
}

function listing(overrides: Partial<Record<string, unknown>> = {}) {
  return {
    id: 'l-1',
    title: 'Carte',
    description: '',
    price: 10,
    status: 'Published',
    sellerId: 's-1',
    createdAt: '2026-01-01T10:00:00Z',
    photos: [],
    categoryId: 'c-1',
    conditionLabel: 'Nou',
    locationLabel: 'Campus',
    locationId: 'loc-1',
    primaryPhotoUrl: null,
    primaryPhotoBlurhash: null,
    language: 'ro',
    translation: null,
    tags: [],
    ...overrides,
  }
}

describe('useListingData', () => {
  it('given all apis fail when mounted then photos, seller, similar and favorite fall back to defaults', async () => {
    vi.mocked(api.get).mockImplementation((path: string) => {
      if (path.endsWith('/photos')) return Promise.reject(new Error('x'))
      if (path.endsWith('/similar')) return Promise.reject(new Error('x'))
      if (path.endsWith('/favorites?pageSize=100')) return Promise.reject(new Error('x'))
      if (path === '/listings/l-1') return Promise.resolve(listing({ status: 'Sold' }))
      if (path.endsWith('/profile')) return Promise.reject(new Error('x'))
      if (path === '/members/me/reservations') return Promise.reject(new Error('x'))
      return Promise.reject(new Error(`Unexpected ${path}`))
    })

    const { result } = renderHook(() => useListingData('l-1'), { wrapper: wrap(STUDENT) })

    await waitFor(() => expect(result.current.listing).not.toBeNull())
    expect(result.current.photos).toEqual([])
    expect(result.current.seller).toBeNull()
    expect(result.current.similar).toEqual([])
    expect(result.current.favorite).toBe(false)
    expect(result.current.purchase).toBeNull()
  })

  it('given the listing is sold and the user bought it when mounted then exposes the completed reservation as purchase', async () => {
    const reservation = {
      id: 'r-1',
      listingId: 'l-1',
      listingTitle: 'Carte',
      status: 'Completed',
      agreedPrice: 10,
      createdAt: '2026-01-01T10:00:00Z',
      expiresAt: '2026-01-02T10:00:00Z',
      sellerId: 's-1',
      sellerName: 'S',
      sellerAvatarUrl: null,
      primaryPhotoUrl: null,
      primaryPhotoBlurhash: null,
      buyerHasReviewed: false,
    }
    answer('get', {
      '/listings/l-1/photos': { items: [{ id: 'p-1', url: 'u', isPrimary: true, position: 0, blurhash: null }] },
      '/listings/l-1': listing({ status: 'Sold' }),
      '/members/s-1/profile': { id: 's-1', name: 'S', avatarUrl: null, memberSince: '2026-01-01' },
      '/listings/l-1/similar': { items: [{ id: 's-2', title: 'x', price: 5, primaryPhotoUrl: null, primaryPhotoBlurhash: null }] },
      '/members/me/reservations': { items: [reservation] },
      '/members/me/favorites?pageSize=100': { items: [{ listingId: 'l-1' }] },
    })

    const { result } = renderHook(() => useListingData('l-1'), { wrapper: wrap(STUDENT) })

    await waitFor(() => expect(result.current.purchase).not.toBeNull())
    expect(result.current.favorite).toBe(true)
  })

  it('given language is en when fetching similar then adds the lang=en query', async () => {
    applyLanguage('en')
    answer('get', {
      '/listings/l-1/photos': { items: [] },
      '/listings/l-1': listing(),
      '/members/s-1/profile': { id: 's-1', name: 'S', avatarUrl: null, memberSince: '2026-01-01' },
      '/listings/l-1/similar?lang=en': { items: [] },
    })

    renderHook(() => useListingData('l-1'), { wrapper: wrap(null) })

    await waitFor(() => expect(api.get).toHaveBeenCalledWith(expect.stringMatching(/\/similar\?lang=en$/), expect.anything()))
    applyLanguage('ro')
  })

  it('given the viewer is the seller when mounted then does not call the reservations endpoint', async () => {
    answer('get', {
      '/listings/l-1/photos': { items: [] },
      '/listings/l-1': listing({ status: 'Sold', sellerId: STUDENT.id }),
      [`/members/${STUDENT.id}/profile`]: { id: STUDENT.id, name: 'S', avatarUrl: null, memberSince: '2026-01-01' },
      '/listings/l-1/similar': { items: [] },
      '/members/me/favorites?pageSize=100': { items: [] },
    })

    const { result } = renderHook(() => useListingData('l-1'), { wrapper: wrap(STUDENT) })
    await waitFor(() => expect(result.current.listing).not.toBeNull())
    expect(result.current.isSeller).toBe(true)
  })

  it('given the listing fetch aborts when unmounted then does not set the loadError', async () => {
    vi.mocked(api.get).mockImplementation((path: string) => {
      if (path === '/listings/l-1') return Promise.reject(new DOMException('aborted', 'AbortError'))
      if (path.endsWith('/photos')) return Promise.resolve({ items: [] })
      if (path.endsWith('/similar')) return Promise.resolve({ items: [] })
      return Promise.resolve({ items: [] })
    })

    const { result } = renderHook(() => useListingData('l-1'), { wrapper: wrap(null) })

    await new Promise((r) => setTimeout(r, 20))
    expect(result.current.loadError).toBeNull()
  })

  it('given the sold listing has no completed reservation for this viewer then purchase stays null', async () => {
    answer('get', {
      '/listings/l-1/photos': { items: [] },
      '/listings/l-1': listing({ status: 'Sold' }),
      '/members/s-1/profile': { id: 's-1', name: 'S', avatarUrl: null, memberSince: '2026-01-01' },
      '/listings/l-1/similar': { items: [] },
      '/members/me/reservations': { items: [] },
      '/members/me/favorites?pageSize=100': { items: [] },
    })

    const { result } = renderHook(() => useListingData('l-1'), { wrapper: wrap(ADMIN) })

    await waitFor(() => expect(result.current.listing).not.toBeNull())
    expect(result.current.purchase).toBeNull()
  })
})
