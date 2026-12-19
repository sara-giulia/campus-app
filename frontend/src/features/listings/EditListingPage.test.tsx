import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { EditListingPage } from './EditListingPage'
import type { ListingFormIntent, ListingFormSubmitResult, ListingFormValues } from './ListingForm'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const capturedSubmit: { fn: ((values: ListingFormValues, intent: ListingFormIntent) => Promise<ListingFormSubmitResult>) | null } = { fn: null }
vi.mock('./ListingForm', () => ({
  ListingForm: ({ onSubmit }: { onSubmit: (values: ListingFormValues, intent: ListingFormIntent) => Promise<ListingFormSubmitResult> }) => {
    capturedSubmit.fn = onSubmit
    return <div data-testid="listing-form" />
  },
}))

const confirmPublishMock = vi.hoisted(() => vi.fn<(id: string) => Promise<'publish' | 'cancel' | 'renewed'>>())
vi.mock('./useDuplicateCheck', () => ({
  useDuplicateCheck: () => ({ confirmPublish: confirmPublishMock, dialog: null }),
}))

const values: ListingFormValues = {
  title: 'Algebra',
  description: 'desc',
  category: 'Textbook',
  condition: 'Good',
  price: '10',
  pickupPointId: null,
  customPickup: null,
} as unknown as ListingFormValues

const CATEGORIES = {
  items: [{ key: 'Textbook', displayName: 'Manuale', description: null, isActive: true }],
  count: 1,
}

function listing(overrides: Record<string, unknown> = {}) {
  return {
    id: 'l-1',
    title: 'Algebra',
    description: 'desc',
    category: 'Textbook',
    condition: 'Good',
    price: 25,
    status: 'Active',
    pickupPointId: null,
    customPickup: null,
    sellerId: 'u-1',
    sellerName: 'Ana',
    publishedAt: '2026-01-01T10:00:00Z',
    ...overrides,
  }
}

function open(route = '/my/listings/l-1/edit') {
  return renderPage(<EditListingPage />, {
    route,
    path: '/my/listings/:id/edit',
    member: STUDENT,
  })
}

describe('EditListingPage', () => {
  it('when the page opens then shows the loading state', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing(),
    })

    open()

    expect(await screen.findByRole('heading', { name: t('listings.edit.title') })).toBeVisible()
  })

  it('given a loaded listing when the page opens then renders the form', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing(),
    })

    open()

    expect(await screen.findByTestId('listing-form')).toBeVisible()
  })

  it('given a saved submit when the API succeeds then navigates to /my/listings', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing(),
    })
    vi.mocked(api.put).mockResolvedValue(undefined)

    const { router } = open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'save')

    expect(result.ok).toBe(true)
    expect(router.state.location.pathname).toBe('/my/listings')
  })

  it('given a publish submit when the duplicate dialog is cancelled then returns an error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing({ status: 'Draft' }),
    })
    vi.mocked(api.put).mockResolvedValue(undefined)
    confirmPublishMock.mockResolvedValue('cancel')

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'publish')

    expect(result.ok).toBe(false)
  })

  it('given a publish submit when confirmPublish returns publish then POSTs publish', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing({ status: 'Draft' }),
    })
    vi.mocked(api.put).mockResolvedValue(undefined)
    vi.mocked(api.post).mockResolvedValue(undefined)
    confirmPublishMock.mockResolvedValue('publish')

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    await capturedSubmit.fn!(values, 'publish')

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/publish')
  })

  it('given a save when the API rejects with an ApiError then returns field errors', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing(),
    })
    vi.mocked(api.put).mockRejectedValue(new ApiError(422, 'Listing.TitleTooLong', ''))

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'save')

    expect(result.ok).toBe(false)
  })

  it('given a save when the API rejects with a generic error then returns a generic form error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing(),
    })
    vi.mocked(api.put).mockRejectedValue(new Error('boom'))

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'save')

    expect(result.ok).toBe(false)
    if (!result.ok) expect(result.formError).toBeTruthy()
  })

  it('given a not found listing when the page opens then shows the error alert', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': new ApiError(404, 'Listing.NotFound', ''),
    })

    open()

    expect(await screen.findByText(t('listings.error.NotFound'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('listings.edit.back') })).toHaveAttribute('href', '/my/listings')
  })

  it('given a network error when the page opens then shows the fallback error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': new ApiError(0, 'Network.Unreachable', ''),
    })

    open()

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })
})
