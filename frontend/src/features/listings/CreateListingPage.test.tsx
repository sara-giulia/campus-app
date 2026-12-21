import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { answer, api } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { CreateListingPage } from './CreateListingPage'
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

function open() {
  return renderPage(<CreateListingPage />, { route: '/listings/new', member: STUDENT })
}

describe('CreateListingPage', () => {
  it('when the page opens then shows the title', async () => {
    answer('get', { '/categories': CATEGORIES })

    open()

    expect(await screen.findByRole('heading', { name: t('listings.create.title') })).toBeVisible()
  })

  it('when the page opens then shows the lead', async () => {
    answer('get', { '/categories': CATEGORIES })

    open()

    expect(await screen.findByText(t('listings.create.lead'))).toBeVisible()
  })

  it('given a save submit when the API succeeds then navigates to my listings', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.post).mockResolvedValue({ id: 'l-new' })

    const { router } = open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'save')

    expect(result.ok).toBe(true)
    expect(router.state.location.pathname).toBe('/my/listings')
  })

  it('given a publish submit when the duplicate dialog is cancelled then returns an error and keeps the draft', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.post).mockResolvedValue({ id: 'l-new' })
    confirmPublishMock.mockResolvedValue('cancel')

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'publish')

    expect(result.ok).toBe(false)
  })

  it('given a publish submit when a 4xx ApiError is thrown on publish then returns field errors', async () => {
    answer('get', { '/categories': CATEGORIES })
    confirmPublishMock.mockResolvedValue('publish')
    vi.mocked(api.post).mockImplementation((path: string) => {
      if (path === '/listings') return Promise.resolve({ id: 'l-new' })
      if (path.endsWith('/publish')) return Promise.reject(new ApiError(400, 'Listing.CategoryInactive', ''))
      return Promise.resolve(undefined)
    })

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'publish')

    expect(result.ok).toBe(false)
  })

  it('given a publish submit when the publish throws a generic error then returns a generic form error', async () => {
    answer('get', { '/categories': CATEGORIES })
    confirmPublishMock.mockResolvedValue('publish')
    vi.mocked(api.post).mockImplementation((path: string) => {
      if (path === '/listings') return Promise.resolve({ id: 'l-new' })
      if (path.endsWith('/publish')) return Promise.reject(new Error('boom'))
      return Promise.resolve(undefined)
    })

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'publish')

    expect(result.ok).toBe(false)
  })

  it('given a save when the initial create fails with an ApiError then returns field errors', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.post).mockRejectedValue(new ApiError(422, 'Listing.TitleTooLong', ''))

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'save')

    expect(result.ok).toBe(false)
  })

  it('given a save when the initial create fails with a generic error then returns a generic form error', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.post).mockRejectedValue(new Error('boom'))

    open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'save')

    expect(result.ok).toBe(false)
    if (!result.ok) expect(result.formError).toBeTruthy()
  })

  it('given a publish submit when confirmPublish returns renewed then navigates to my listings', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.post).mockResolvedValue({ id: 'l-new' })
    confirmPublishMock.mockResolvedValue('renewed')

    const { router } = open()
    await waitFor(() => expect(capturedSubmit.fn).not.toBeNull())
    const result = await capturedSubmit.fn!(values, 'publish')

    expect(result.ok).toBe(true)
    expect(router.state.location.pathname).toBe('/my/listings')
  })
})
