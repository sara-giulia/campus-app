import { screen, waitFor } from '@testing-library/react'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer, pending } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import type { GetCategoriesResponse } from './categories'
import { ListingGalleryField } from './ListingGalleryField'
import { localEntry, type PhotoEntry } from './photoEntries'
import type { Category, SuggestCategoryResponse } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES: GetCategoriesResponse = {
  items: [
    { key: 'Textbook', displayName: 'Manuale', description: null, isActive: true },
    { key: 'Electronics', displayName: 'Electronice', description: null, isActive: true },
    { key: 'Other', displayName: 'Vechi', description: null, isActive: false },
  ],
  count: 3,
}

function stubObjectUrl() {
  let n = 0
  vi.stubGlobal(
    'URL',
    Object.assign(URL, {
      createObjectURL: vi.fn(() => `blob:local-${++n}`),
      revokeObjectURL: vi.fn(),
    }),
  )
}

function jpeg(name = 'first.jpg'): File {
  return new File([new Uint8Array(16)], name, { type: 'image/jpeg' })
}

interface OpenOptions {
  photos?: PhotoEntry[]
  disabled?: boolean
  showSuggestions?: boolean
  initialCategory?: Category
}

function openField(options: OpenOptions = {}) {
  answer('get', { '/categories': CATEGORIES })
  const onPhotosChange = vi.fn<(photos: PhotoEntry[]) => void>()
  const onCategoryApplied = vi.fn<(key: Category) => void>()
  const rendered = renderPage(
    <ListingGalleryField
      photos={options.photos ?? []}
      onPhotosChange={onPhotosChange}
      disabled={options.disabled ?? false}
      showSuggestions={options.showSuggestions}
      initialCategory={options.initialCategory}
      onCategoryApplied={onCategoryApplied}
    />,
  )
  return { ...rendered, onPhotosChange, onCategoryApplied }
}

beforeEach(() => {
  stubObjectUrl()
})

describe('ListingGalleryField', () => {
  it('given no photo when the field opens then renders the picker and no suggestion panel', () => {
    openField({ showSuggestions: true })

    expect(screen.getByText(t('listings.photo.title'))).toBeVisible()
    expect(screen.queryByText(t('listingForm.photoCategorySuggestion'))).not.toBeInTheDocument()
  })

  it('given no showSuggestions when a local photo is set then still shows no suggestion panel', () => {
    openField({ photos: [localEntry(jpeg())] })

    expect(screen.queryByText(t('listingForm.photoCategorySuggestion'))).not.toBeInTheDocument()
  })

  it('given a local photo when the panel starts then shows the loading text', () => {
    vi.mocked(api.post).mockReturnValue(pending())

    openField({ showSuggestions: true, photos: [localEntry(jpeg())] })

    expect(screen.getByText(t('listingForm.photoCategoryLoading'))).toBeVisible()
  })

  it('given a local photo and an active suggestion when it comes back then shows the confidence and the apply button', async () => {
    const suggestion: SuggestCategoryResponse = { category: 'Electronics', confidence: 0.9 }
    answer('post', { '/listings/category-suggestion/photo': suggestion })
    const { user, onCategoryApplied } = openField({ showSuggestions: true, photos: [localEntry(jpeg())] })

    const applyButton = await screen.findByRole('button', { name: t('listingForm.useCategory', { name: 'Electronice' }) })
    expect(screen.getByText(t('listingForm.categoryConfidence', { name: 'Electronice', percent: '90' }))).toBeVisible()
    await user.click(applyButton)

    expect(onCategoryApplied).toHaveBeenCalledWith('Electronics')
  })

  it('given a local photo and a null-category suggestion when it comes back then shows the no-sure-category text with no apply button', async () => {
    answer('post', { '/listings/category-suggestion/photo': { category: null, confidence: 0.3 } })

    openField({ showSuggestions: true, photos: [localEntry(jpeg())] })

    expect(await screen.findByText(t('listingForm.noSureCategory', { percent: '30' }))).toBeVisible()
    expect(screen.queryByRole('button', { name: /listingForm\.useCategory/ })).not.toBeInTheDocument()
  })

  it('given a local photo and an inactive suggestion when it comes back then shows the inactive marker and no apply button', async () => {
    answer('post', { '/listings/category-suggestion/photo': { category: 'Other', confidence: 0.6 } })

    openField({ showSuggestions: true, photos: [localEntry(jpeg())] })

    const inactiveName = t('listingForm.inactive', { name: 'Vechi' })
    expect(await screen.findByText(t('listingForm.categoryConfidence', { name: inactiveName, percent: '60' }))).toBeVisible()
    expect(screen.queryByRole('button', { name: t('listingForm.useCategory', { name: inactiveName }) })).not.toBeInTheDocument()
  })

  it('given the server has no photo model when the suggestion returns 503 then shows no suggestion panel', async () => {
    answer('post', { '/listings/category-suggestion/photo': new ApiError(503, 'PhotoCategory.Unavailable', 'off') })

    openField({ showSuggestions: true, photos: [localEntry(jpeg())] })

    await waitFor(() => expect(api.post).toHaveBeenCalled())
    expect(screen.queryByText(t('listingForm.photoCategorySuggestion'))).not.toBeInTheDocument()
  })

  it('given a crash when the photo suggestion fails then shows the unexpected error', async () => {
    answer('post', { '/listings/category-suggestion/photo': new TypeError('boom') })

    openField({ showSuggestions: true, photos: [localEntry(jpeg())] })

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given the seller changes the first photo mid-request then ignores the old answer and shows only the new one', async () => {
    let rejectFirst!: (err: Error) => void
    const firstPromise = new Promise<SuggestCategoryResponse>((_, reject) => {
      rejectFirst = reject
    })
    vi.mocked(api.post)
      .mockReturnValueOnce(firstPromise)
      .mockResolvedValueOnce({ category: 'Textbook', confidence: 0.6 } satisfies SuggestCategoryResponse)
    answer('get', { '/categories': CATEGORIES })

    function Wrapper() {
      const first = localEntry(jpeg('one.jpg'))
      const second = localEntry(jpeg('two.jpg'))
      const [photos, setPhotos] = useState<PhotoEntry[]>([first])
      return (
        <>
          <ListingGalleryField
            photos={photos}
            onPhotosChange={setPhotos}
            disabled={false}
            showSuggestions
            onCategoryApplied={() => {}}
          />
          <button type="button" onClick={() => setPhotos([second])}>switch</button>
        </>
      )
    }
    const { user } = renderPage(<Wrapper />)
    expect(screen.getByText(t('listingForm.photoCategoryLoading'))).toBeVisible()

    await user.click(screen.getByRole('button', { name: 'switch' }))
    rejectFirst(new Error('late'))

    expect(await screen.findByText(t('listingForm.categoryConfidence', { name: 'Manuale', percent: '60' }))).toBeVisible()
  })
})
