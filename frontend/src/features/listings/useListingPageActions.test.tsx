import { act, renderHook, waitFor } from '@testing-library/react'
import { MemoryRouter, Routes, Route } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { api } from '../../test/apiClient'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import { useListingPageActions } from './useListingPageActions'
import type { ListingDetail } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function wrapper() {
  return ({ children }: { children: React.ReactNode }) => (
    <LanguageProvider>
      <MemoryRouter initialEntries={['/listings/l-1']}>
        <Routes>
          <Route path="/listings/:id" element={<>{children}</>} />
          <Route path="*" element={null} />
        </Routes>
      </MemoryRouter>
    </LanguageProvider>
  )
}

const listing: ListingDetail = {
  id: 'l-1',
  slug: 'algebra',
  title: 'Algebra',
  description: 'desc',
  price: 100,
  currency: 'RON',
  status: 'Active',
  categoryId: 'cat-1',
  photos: [],
  pickupPointId: null,
  customPickup: null,
  seller: {
    id: 'u-2',
    name: 'Ana',
    avatarUrl: null,
    rating: null,
    ratingsCount: 0,
    createdAt: '2026-01-01T00:00:00Z',
  },
  createdAt: '2026-01-01T00:00:00Z',
  updatedAt: '2026-01-01T00:00:00Z',
  viewsCount: 0,
  favoritesCount: 0,
  englishTitle: null,
  englishDescription: null,
  publishedAt: '2026-01-01T00:00:00Z',
  reservation: null,
  categoryPath: [],
  attributes: {},
  translationSource: null,
  isFavorite: false,
  myReservation: null,
  myReservationExpiresAt: null,
  isMine: false,
  promoted: false,
  promotedUntil: null,
} as unknown as ListingDetail

beforeEach(() => {
  vi.resetAllMocks()
  stable.setListing.mockReset()
  stable.setFavorite.mockReset()
})

afterEach(() => {
  vi.unstubAllGlobals()
})

const stable = { setListing: vi.fn(), setFavorite: vi.fn() }

function useActions(overrides: Partial<Parameters<typeof useListingPageActions>[0]> = {}) {
  const result = useListingPageActions({ id: 'l-1', favorite: false, setListing: stable.setListing, setFavorite: stable.setFavorite, ...overrides })
  return { actions: result, setListing: stable.setListing, setFavorite: stable.setFavorite }
}

describe('useListingPageActions', () => {
  it('given a non-favorite listing when toggled then calls POST and sets favorite to true', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)
    const { result } = renderHook(() => useActions({ favorite: false }), { wrapper: wrapper() })

    await act(async () => {
      await result.current.actions.toggleFavorite()
    })

    expect(api.post).toHaveBeenCalledWith('/members/me/favorites/l-1')
    expect(result.current.setFavorite).toHaveBeenCalledWith(true)
  })

  it('given a favorite listing when toggled then calls DELETE and sets favorite to false', async () => {
    vi.mocked(api.delete).mockResolvedValue(undefined)
    const { result } = renderHook(() => useActions({ favorite: true }), { wrapper: wrapper() })

    await act(async () => {
      await result.current.actions.toggleFavorite()
    })

    expect(api.delete).toHaveBeenCalledWith('/members/me/favorites/l-1')
    expect(result.current.setFavorite).toHaveBeenCalledWith(false)
  })

  it('given toggle fails when called then exposes the error message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))
    const { result } = renderHook(() => useActions({ favorite: false }), { wrapper: wrapper() })

    await act(async () => {
      await result.current.actions.toggleFavorite()
    })

    expect(result.current.actions.actionError).not.toBeNull()
  })

  it('given share success when called then copies the og url and sets the notice', async () => {
    vi.mocked(api.get).mockResolvedValue({ ogUrl: 'https://example.test/og/l-1' })
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...globalThis.navigator, clipboard: { writeText } })

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.share()
    })

    expect(writeText).toHaveBeenCalledWith('https://example.test/og/l-1')
    expect(result.current.actions.notice).not.toBeNull()
  })

  it('given clipboard denied when sharing then sets a share-failed error', async () => {
    vi.mocked(api.get).mockResolvedValue({ ogUrl: 'https://example.test/og/l-1' })
    const writeText = vi.fn().mockRejectedValue(new Error('blocked'))
    vi.stubGlobal('navigator', { ...globalThis.navigator, clipboard: { writeText } })

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.share()
    })

    expect(result.current.actions.actionError).not.toBeNull()
  })

  it('given reserve when succeeding then reloads the listing and sets the notice', async () => {
    vi.mocked(api.post).mockResolvedValue({ reservationId: 'r-1', expiresAt: '2026-01-02T00:00:00Z' })
    vi.mocked(api.get).mockResolvedValue(listing)

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.reserve()
    })

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/reservations')
    expect(result.current.setListing).toHaveBeenCalledWith(listing)
    expect(result.current.actions.notice).not.toBeNull()
  })

  it('given promote when succeeding then redirects the browser to the checkout url', async () => {
    vi.mocked(api.post).mockResolvedValue({ sessionId: 'cs-1', url: 'https://checkout.test/x' })
    const original = window.location
    const location = { href: '' } as unknown as Location
    Object.defineProperty(window, 'location', { value: location, writable: true })

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.promote()
    })

    expect(location.href).toBe('https://checkout.test/x')
    Object.defineProperty(window, 'location', { value: original, writable: true })
  })

  it('given makeOffer when succeeding then clears the offer error', async () => {
    vi.mocked(api.post).mockResolvedValue({ conversationId: 'c-1' })

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.makeOffer(90)
    })

    expect(result.current.actions.offerError).toBeNull()
  })

  it('given makeOffer when the api rejects then sets an offer error and rethrows', async () => {
    const err = new ApiError(400, 'Listing.OfferTooLow', '')
    vi.mocked(api.post).mockRejectedValue(err)

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    let threw = false
    await act(async () => {
      try {
        await result.current.actions.makeOffer(10)
      } catch {
        threw = true
      }
    })

    expect(threw).toBe(true)
    await waitFor(() => expect(result.current.actions.offerError).not.toBeNull())
  })

  it('given clearOfferError when called then clears the error', async () => {
    const err = new ApiError(400, 'Listing.OfferTooLow', '')
    vi.mocked(api.post).mockRejectedValue(err)

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      try {
        await result.current.actions.makeOffer(10)
      } catch {
        /* expected */
      }
    })
    expect(result.current.actions.offerError).not.toBeNull()

    act(() => result.current.actions.clearOfferError())
    expect(result.current.actions.offerError).toBeNull()
  })

  it('given sendMessage when succeeding then calls the API', async () => {
    vi.mocked(api.post).mockResolvedValue({ conversationId: 'c-9' })

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.sendMessage('hello')
    })

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/conversations', { text: 'hello' })
  })

  it('given report when succeeding then sets a thanks notice', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.report('scam')
    })

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/reports', { reason: 'scam' })
    expect(result.current.actions.notice).not.toBeNull()
  })

  it('given setNotice when called then overwrites the notice', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    await act(async () => {
      await result.current.actions.report('scam')
    })
    expect(result.current.actions.notice).not.toBeNull()

    act(() => result.current.actions.setNotice(null))
    expect(result.current.actions.notice).toBeNull()
  })

  it('given a running action when another starts then busy reflects the active one', async () => {
    let resolveIt: ((v: unknown) => void) | null = null
    vi.mocked(api.post).mockReturnValue(
      new Promise<unknown>((resolve) => {
        resolveIt = resolve
      }) as never,
    )

    const { result } = renderHook(() => useActions(), { wrapper: wrapper() })
    let pending: Promise<void> | null = null
    act(() => {
      pending = result.current.actions.reserve()
    })

    await waitFor(() => expect(result.current.actions.busy).toBe('reserve'))

    ;(resolveIt as ((v: unknown) => void) | null)?.({ reservationId: 'r-1', expiresAt: '2026-01-02T00:00:00Z' })
    vi.mocked(api.get).mockResolvedValue(listing)
    await act(async () => {
      await pending
    })
    expect(result.current.actions.busy).toBeNull()
  })
})
