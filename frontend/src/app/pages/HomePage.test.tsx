import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import type { GetListingsResponse, ListingSummary } from '../../features/listings/types'
import { HomePage } from './HomePage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const LATEST = '/listings?pageSize=8'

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

function latest(items: ListingSummary[]): GetListingsResponse {
  return { items, count: items.length, totalCount: items.length, page: 1, pageSize: 8 }
}

describe('HomePage', () => {
  it('given a visitor when the page opens then offers see listings and login', async () => {
    answer('get', { [LATEST]: latest([]) })

    renderPage(<HomePage />, { route: '/' })

    expect(screen.getByRole('link', { name: new RegExp(t('home.seeListings')) })).toHaveAttribute('href', '/listings')
    expect(screen.getByRole('link', { name: t('layout.login') })).toHaveAttribute('href', '/login')
  })

  it('given a signed-in member when the page opens then offers see listings and publish', async () => {
    answer('get', { [LATEST]: latest([]) })

    renderPage(<HomePage />, { route: '/', member: STUDENT })

    expect(screen.getByRole('link', { name: new RegExp(t('home.seeListings')) })).toHaveAttribute('href', '/listings')
    expect(screen.getByRole('link', { name: t('home.publish') })).toHaveAttribute('href', '/listings/new')
  })

  it('when the page opens then shows the hero title and lead', async () => {
    answer('get', { [LATEST]: latest([]) })

    renderPage(<HomePage />, { route: '/' })

    expect(screen.getByRole('heading', { name: t('home.title') })).toBeVisible()
    expect(screen.getByText(t('home.lead'))).toBeVisible()
    expect(screen.getByText(t('home.tile.books'))).toBeVisible()
    expect(screen.getByText(t('home.tile.electronics'))).toBeVisible()
    expect(screen.getByText(t('home.tile.notes'))).toBeVisible()
    expect(screen.getByText(t('home.tile.lab'))).toBeVisible()
  })

  it('given listings when the page opens then shows the latest section with a link to all listings', async () => {
    answer('get', { [LATEST]: latest([LISTING]) })

    renderPage(<HomePage />, { route: '/' })

    expect(await screen.findByRole('heading', { name: t('listings.latest.title') })).toBeVisible()
    expect(screen.getByRole('link', { name: t('listings.latest.seeAll') })).toHaveAttribute('href', '/listings')
  })

  it('given the API is unreachable when the page opens then still shows the hero and hides the latest section', async () => {
    answer('get', { [LATEST]: new ApiError(0, 'Network.Unreachable', 'unreachable') })

    renderPage(<HomePage />, { route: '/' })

    expect(screen.getByRole('heading', { name: t('home.title') })).toBeVisible()
    await waitFor(() => {
      expect(screen.queryByRole('heading', { name: t('listings.latest.title') })).not.toBeInTheDocument()
    })
  })
})
