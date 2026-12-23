import { act, renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { ApiError } from '../../api/errors'
import { api } from '../../test/apiClient'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import { useListingActions } from './useListingActions'
import type { MyListingItem } from './myListings'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const confirmPublishMock = vi.hoisted(() => vi.fn<(id: string) => Promise<'publish' | 'cancel'>>())
vi.mock('./useDuplicateCheck', () => ({
  useDuplicateCheck: () => ({ confirmPublish: confirmPublishMock, dialog: null }),
}))

function listing(overrides: Partial<MyListingItem> = {}): MyListingItem {
  return {
    id: 'l-1',
    sellerId: 'u-1',
    title: 'Algebra',
    category: { id: 'cat-1', slug: 'books', name: 'Books', isActive: true, parentId: null, position: 0 } as unknown as MyListingItem['category'],
    condition: 'New',
    price: 100,
    status: 'Active',
    createdAt: '2026-01-01T00:00:00Z',
    expiresAt: '2026-02-01T00:00:00Z',
    reservedPrice: null,
    reservationId: null,
    reservedByMemberId: null,
    reservedByName: null,
    reservationConversationId: null,
    coverPhotoUrl: null,
    promotedUntil: null,
    ...overrides,
  }
}

const wrapper = ({ children }: { children: React.ReactNode }) => <LanguageProvider>{children}</LanguageProvider>

const options = { reload: vi.fn().mockResolvedValue(undefined), setFormError: vi.fn() }

beforeEach(() => {
  vi.resetAllMocks()
  options.reload.mockResolvedValue(undefined)
})

describe('useListingActions', () => {
  it('given delete when the api succeeds then reloads the list', async () => {
    vi.mocked(api.delete).mockResolvedValue(undefined)

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleDelete(listing())
    })

    expect(api.delete).toHaveBeenCalledWith('/listings/l-1')
    expect(options.reload).toHaveBeenCalled()
  })

  it('given delete when the api refuses with an ApiError then puts the row into rowError', async () => {
    vi.mocked(api.delete).mockRejectedValue(new ApiError(400, 'Listing.NotDeletable', 'nope'))

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleDelete(listing())
    })

    expect(result.current.rowError['l-1']).toBeTruthy()
  })

  it('given delete when a generic error is thrown then sets a form-level error', async () => {
    vi.mocked(api.delete).mockRejectedValue(new Error('boom'))

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleDelete(listing())
    })

    expect(options.setFormError).toHaveBeenCalled()
  })

  it('given publish of a draft missing a field when called then shows a row error and does not publish', async () => {
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing({ category: null }))
    })

    expect(api.post).not.toHaveBeenCalled()
    expect(result.current.rowError['l-1']).toBeTruthy()
  })

  it('given publish when the seller confirms then calls publish and reloads', async () => {
    confirmPublishMock.mockResolvedValue('publish')
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing())
    })

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/publish')
    expect(options.reload).toHaveBeenCalled()
  })

  it('given publish when the seller cancels in the dialog then does not publish', async () => {
    confirmPublishMock.mockResolvedValue('cancel')

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing())
    })

    expect(api.post).not.toHaveBeenCalled()
  })

  it('given publish when the api refuses with CategoryInactive then shows the specific message', async () => {
    confirmPublishMock.mockResolvedValue('publish')
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'Listing.CategoryInactive', ''))

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing())
    })

    expect(result.current.rowError['l-1']).toBeTruthy()
  })

  it('given renew when the api succeeds then reloads the list', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleRenew(listing())
    })

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/renew')
    expect(options.reload).toHaveBeenCalled()
  })

  it('given renew when the api refuses with CategoryInactive then shows the specific message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'Listing.CategoryInactive', ''))

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleRenew(listing())
    })

    expect(result.current.rowError['l-1']).toBeTruthy()
  })

  it('given promote when the api succeeds then redirects the browser to the Stripe URL', async () => {
    vi.mocked(api.post).mockResolvedValue({ sessionId: 'cs-1', url: 'https://checkout.test/x' })
    const original = window.location
    const location = { href: '' } as unknown as Location
    Object.defineProperty(window, 'location', { value: location, writable: true })

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePromote(listing())
    })

    expect(location.href).toBe('https://checkout.test/x')
    Object.defineProperty(window, 'location', { value: original, writable: true })
  })

  it('given promote when the api refuses with StripeNotConfigured then shows the specific message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(503, 'Payment.StripeNotConfigured', ''))

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePromote(listing())
    })

    await waitFor(() => expect(result.current.rowError['l-1']).toBeTruthy())
  })

  it('given promote when a generic error is thrown then sets a form error', async () => {
    vi.mocked(api.post).mockRejectedValue(new Error('boom'))

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePromote(listing())
    })

    expect(options.setFormError).toHaveBeenCalled()
  })

  it('given delete when the api rejects with an unknown ApiError then falls back to the error message', async () => {
    vi.mocked(api.delete).mockRejectedValue(new ApiError(500, 'Listing.Random', 'specific delete msg'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleDelete(listing())
    })
    expect(result.current.rowError['l-1']).toBe('specific delete msg')
  })

  it('given publish when the api rejects with an unknown ApiError then falls back to the error message', async () => {
    confirmPublishMock.mockResolvedValue('publish')
    vi.mocked(api.post).mockRejectedValue(new ApiError(500, 'Listing.Random', 'specific publish msg'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing())
    })
    expect(result.current.rowError['l-1']).toBe('specific publish msg')
  })

  it('given renew when the api rejects with an unknown ApiError then falls back to the error message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(500, 'Listing.Random', 'specific renew msg'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleRenew(listing())
    })
    expect(result.current.rowError['l-1']).toBe('specific renew msg')
  })

  it('given promote when the api rejects with an unknown ApiError then falls back to the error message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(500, 'Listing.Random', 'specific promote msg'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePromote(listing())
    })
    expect(result.current.rowError['l-1']).toBe('specific promote msg')
  })

  it('given renew when a generic error is thrown then sets a form error', async () => {
    vi.mocked(api.post).mockRejectedValue(new Error('boom'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleRenew(listing())
    })
    expect(options.setFormError).toHaveBeenCalled()
  })

  it('given publish when a generic error is thrown then sets a form error', async () => {
    confirmPublishMock.mockResolvedValue('publish')
    vi.mocked(api.post).mockRejectedValue(new Error('boom'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing())
    })
    expect(options.setFormError).toHaveBeenCalled()
  })

  it('given publish when confirmPublish returns renewed then still reloads the list', async () => {
    confirmPublishMock.mockResolvedValue('renewed' as never)

    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing())
    })

    expect(options.reload).toHaveBeenCalled()
  })

  it('given delete when placeListingError returns a field-only error then falls back to the error message', async () => {
    // Listing.TitleTooLong sets placed.fields.title with form: null, so messageOf falls back to err.message.
    vi.mocked(api.delete).mockRejectedValue(new ApiError(422, 'Listing.TitleTooLong', 'tttl'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleDelete(listing())
    })
    expect(result.current.rowError['l-1']).toBe('tttl')
  })

  it('given publish when placeListingError returns a field-only error then uses the field message', async () => {
    confirmPublishMock.mockResolvedValue('publish')
    vi.mocked(api.post).mockRejectedValue(new ApiError(422, 'Listing.TitleEmpty', ''))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePublish(listing())
    })
    expect(result.current.rowError['l-1']).toBeTruthy()
  })

  it('given renew when placeListingError returns a field-only error then falls back to err.message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(422, 'Listing.TitleTooLong', 'rr'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handleRenew(listing())
    })
    expect(result.current.rowError['l-1']).toBe('rr')
  })

  it('given promote when placeListingError returns a field-only error then falls back to err.message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(422, 'Listing.TitleTooLong', 'pp'))
    const { result } = renderHook(() => useListingActions(options), { wrapper })
    await act(async () => {
      await result.current.handlePromote(listing())
    })
    expect(result.current.rowError['l-1']).toBe('pp')
  })
})
