import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import type { GetListingsResponse, ListingSummary } from './types'
import { LatestListings } from './LatestListings'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const RO_PATH = '/listings?pageSize=8'
const EN_PATH = '/listings?pageSize=8&lang=en'

const LISTING: ListingSummary = {
  id: 'l-1',
  title: 'Algebra liniară',
  price: 25,
  currency: 'RON',
  thumbnailUrl: null,
  category: 'Textbook',
  condition: 'Good',
  status: 'Active',
  sellerId: 's-1',
  sellerName: 'Ana',
  publishedAt: '2026-01-01T10:00:00Z',
}

function list(items: ListingSummary[]): GetListingsResponse {
  return { items, count: items.length, totalCount: items.length, page: 1, pageSize: 8 }
}

describe('LatestListings', () => {
  it('given listings when the page opens then shows the section title and a link to all listings', async () => {
    answer('get', { [RO_PATH]: list([LISTING]) })

    renderPage(<LatestListings />)

    expect(await screen.findByRole('heading', { name: t('listings.latest.title') })).toBeVisible()
    expect(screen.getByRole('link', { name: t('listings.latest.seeAll') })).toHaveAttribute('href', '/listings')
  })

  it('given no listings when the page opens then shows nothing', async () => {
    answer('get', { [RO_PATH]: list([]) })

    const { container } = renderPage(<LatestListings />)

    await new Promise((r) => setTimeout(r, 0))
    expect(container.querySelector('.home-latest')).toBeNull()
  })

  it('given the api fails when the page opens then shows nothing', async () => {
    answer('get', { [RO_PATH]: new ApiError(0, 'Network.Unreachable', '') })

    const { container } = renderPage(<LatestListings />)

    await new Promise((r) => setTimeout(r, 0))
    expect(container.querySelector('.home-latest')).toBeNull()
  })

  it('given English is active when the page opens then asks the listings in English', async () => {
    answer('get', { [EN_PATH]: list([LISTING]) })

    renderPage(<LatestListings />, { language: 'en' })

    expect(await screen.findByRole('heading', { name: t('listings.latest.title') })).toBeVisible()
  })
})
