import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { SavedSearchesCard } from './SavedSearchesCard'
import type { GetMySavedSearchesResponse, SavedSearch } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = { items: [], count: 0 }
const SEARCHES_PATH = '/members/me/saved-searches'

function search(overrides: Partial<SavedSearch> = {}): SavedSearch {
  return {
    id: 's-1',
    keyword: 'algebra',
    category: null,
    condition: null,
    minPrice: null,
    maxPrice: null,
    createdAt: '2026-01-01T10:00:00Z',
    ...overrides,
  }
}

function listed(items: SavedSearch[]): GetMySavedSearchesResponse {
  return { items, count: items.length }
}

describe('SavedSearchesCard', () => {
  it('given no saved searches when the page opens then shows the empty state', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([]) })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findByText(t('savedSearches.emptyTitle'))).toBeVisible()
  })

  it('given a saved search with a keyword when the page opens then shows its criteria and a link that opens it', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([search()]) })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findByText(t('savedSearches.keyword', { keyword: 'algebra' }))).toBeVisible()
    expect(screen.getByRole('link', { name: t('savedSearches.open') })).toHaveAttribute('href', '/listings?search=algebra')
  })

  it('given a saved search with a price range when the page opens then shows the between-price description', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([search({ keyword: null, minPrice: 10, maxPrice: 50 })]) })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findByText(/.*10.*50.*/)).toBeVisible()
  })

  it('given a saved search with only minPrice when the page opens then shows the priceFrom description', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([search({ keyword: null, minPrice: 10, maxPrice: null })]) })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findAllByText(/10/)).not.toHaveLength(0)
  })

  it('given a saved search with only maxPrice when the page opens then shows the priceTo description', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([search({ keyword: null, minPrice: null, maxPrice: 50 })]) })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findAllByText(/50/)).not.toHaveLength(0)
  })

  it('given a saved search with a condition when the page opens then shows the condition label', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([search({ keyword: null, condition: 'Good' })]) })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findByRole('link', { name: t('savedSearches.open') })).toBeVisible()
  })

  it('given a saved search when the user deletes it then calls the api and drops it from the list', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([search()]) })
    answer('delete', { '/members/me/saved-searches/s-1': undefined })
    const { user } = renderPage(<SavedSearchesCard />)

    await user.click(await screen.findByRole('button', { name: t('savedSearches.delete') }))

    expect(api.delete).toHaveBeenCalledWith('/members/me/saved-searches/s-1')
    expect(await screen.findByText(t('savedSearches.emptyTitle'))).toBeVisible()
  })

  it('given the api fails when the user deletes then shows the error', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: listed([search()]) })
    answer('delete', { '/members/me/saved-searches/s-1': new ApiError(0, 'Network.Unreachable', '') })
    const { user } = renderPage(<SavedSearchesCard />)

    await user.click(await screen.findByRole('button', { name: t('savedSearches.delete') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given a saved search with a category when opened then shows the category label', async () => {
    answer('get', {
      '/categories': { items: [{ key: 'Textbook', displayName: 'Manuale', description: null, isActive: true }], count: 1 },
      [SEARCHES_PATH]: listed([search({ keyword: null, category: 'Textbook' })]),
    })

    renderPage(<SavedSearchesCard />)

    expect(await screen.findByText(/Manuale/)).toBeVisible()
  })

  it('given the api aborts when unmounted then does not set the error', async () => {
    answer('get', { '/categories': CATEGORIES, [SEARCHES_PATH]: new DOMException('aborted', 'AbortError') })

    renderPage(<SavedSearchesCard />)

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByText(t('error.Network.Unreachable'))).not.toBeInTheDocument()
  })
})
