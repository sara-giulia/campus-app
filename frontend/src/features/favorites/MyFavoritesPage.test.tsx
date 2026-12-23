import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import type { GetMyFavoritesResponse, MyFavoriteItem } from '../listings/publicTypes'
import { MyFavoritesPage } from './MyFavoritesPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const FIRST_PAGE = '/members/me/favorites?page=1&pageSize=10'
const SECOND_PAGE = '/members/me/favorites?page=2&pageSize=10'
const CATEGORIES = { items: [], count: 0 }

const FAVORITE: MyFavoriteItem = {
  listingId: 'l-1',
  title: 'Algebra liniară',
  category: 'Textbook',
  condition: 'Good',
  price: 25,
  status: 'Active',
  favoritedAt: '2026-01-01T10:00:00Z',
}

function favorites(items: MyFavoriteItem[], totalCount = items.length, page = 1): GetMyFavoritesResponse {
  return { items, count: items.length, totalCount, page, pageSize: 10 }
}

describe('MyFavoritesPage', () => {
  it('given a saved listing when the page opens then links its title to the listing', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([FAVORITE]) })

    renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })

    expect(await screen.findByRole('link', { name: FAVORITE.title })).toHaveAttribute('href', '/listings/l-1')
  })

  it('given no saved listing when the page opens then shows the empty state', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([]) })

    renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })

    expect(await screen.findByText(t('favorites.emptyTitle'))).toBeVisible()
  })

  it('given a saved listing when the member removes it then deletes it and shows the empty state', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([FAVORITE]) })
    answer('delete', { '/members/me/favorites/l-1': undefined })
    const { user } = renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })
    const remove = await screen.findByRole('button', { name: t('favorites.remove') })

    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([]) })
    await user.click(remove)

    expect(await screen.findByText(t('favorites.emptyTitle'))).toBeVisible()
    expect(api.delete).toHaveBeenCalledWith('/members/me/favorites/l-1')
  })

  it('given the API fails when removing then shows the error alert', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([FAVORITE]) })
    answer('delete', { '/members/me/favorites/l-1': new ApiError(0, 'Network.Unreachable', '') })
    const { user } = renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })

    await user.click(await screen.findByRole('button', { name: t('favorites.remove') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given the API is unreachable when the page opens then shows the network error', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given a favorite that is no longer active when the page opens then shows the status badge', async () => {
    answer('get', { '/categories': CATEGORIES, [FIRST_PAGE]: favorites([{ ...FAVORITE, status: 'Sold' }]) })

    renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })

    expect(await screen.findByText(/V[aâ]ndut/i)).toBeVisible()
  })

  it('given the last item of page 2 is removed when the member removes it then goes back to page 1', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      [FIRST_PAGE]: favorites([FAVORITE, { ...FAVORITE, listingId: 'l-2', title: 'Fizica' }], 11, 1),
      [SECOND_PAGE]: favorites([{ ...FAVORITE, listingId: 'l-3', title: 'Chimie' }], 11, 2),
    })
    answer('delete', { '/members/me/favorites/l-3': undefined })
    const { user } = renderPage(<MyFavoritesPage />, { route: '/my/favorites', member: STUDENT })

    await user.click(await screen.findByRole('button', { name: '2' }))
    await screen.findByRole('link', { name: 'Chimie' })
    await user.click(screen.getByRole('button', { name: t('favorites.remove') }))

    expect(await screen.findByRole('link', { name: 'Algebra liniară' })).toBeVisible()
  })
})
