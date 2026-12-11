import { screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import type { TKey } from '../../i18n/ro'
import type { GetPickupPointsResponse } from '../pickup-points/types'
import { BrowsePage } from './BrowsePage'
import type { GetCategoriesResponse } from './categories'
import type { GetListingPhotosResponse } from './publicTypes'
import type { GetListingsResponse, ListingSummary } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const ALL = '/listings?page=1&pageSize=12'
const CATEGORIES: GetCategoriesResponse = {
  items: [
    { key: 'Textbook', displayName: 'Manuale', description: null, isActive: true },
    { key: 'Notes', displayName: 'Notițe', description: null, isActive: true },
    { key: 'Electronics', displayName: 'Electronice', description: null, isActive: true },
    { key: 'LabEquipment', displayName: 'Echipament de laborator', description: null, isActive: true },
    { key: 'Other', displayName: 'Altele', description: null, isActive: true },
  ],
  count: 5,
}
const NO_POINTS: GetPickupPointsResponse = { items: [], count: 0 }
const NO_PHOTOS: GetListingPhotosResponse = { items: [], count: 0 }
const LISTING: ListingSummary = {
  id: 'l-1',
  sellerId: 's-1',
  title: 'Calculator Casio fx-991EX',
  category: 'Electronics',
  condition: 'Good',
  price: 120,
  status: 'Active',
  pickupPointId: null,
  customPickup: null,
  isPromoted: false,
}

function results(items: ListingSummary[]): GetListingsResponse {
  return { items, count: items.length, totalCount: items.length, page: 1, pageSize: 12 }
}

// The API: no listing without filters, LISTING for the filtered query the test expects.
function serve(listings: Record<string, GetListingsResponse | Error>) {
  answer('get', { '/categories': CATEGORIES, '/pickup-points': NO_POINTS, '/listings/l-1/photos': NO_PHOTOS, ...listings })
}

function serveFiltered(filteredPath: string) {
  serve({ [ALL]: results([]), [filteredPath]: results([LISTING]) })
}

function openPage(route = '/listings') {
  return renderPage(<BrowsePage />, { route, path: '/listings' })
}

function filter(legend: TKey) {
  return within(screen.getByRole('group', { name: t(legend) })).getByRole('combobox')
}

async function pageLoaded() {
  await screen.findByText(t('listings.browse.noneTitle'))
}

async function filteredResultShown() {
  await screen.findByRole('link', { name: new RegExp(LISTING.title) })
}

describe('BrowsePage', () => {
  it('given no filter when the page opens then asks for the first page and shows the empty state', async () => {
    serve({ [ALL]: results([]) })

    openPage()

    expect(await screen.findByText(t('listings.browse.noneTitle'))).toBeVisible()
    expect(api.get).toHaveBeenCalledWith(ALL, expect.anything())
  })

  it('given a listing when the page opens then shows the count and links the card to the listing', async () => {
    serve({ [ALL]: results([LISTING]) })

    openPage()

    expect(await screen.findByText(t('listings.browse.countOne'))).toBeVisible()
    expect(screen.getByRole('link', { name: new RegExp(LISTING.title) })).toHaveAttribute('href', '/listings/l-1')
  })

  it('given the api fails when the page opens then shows the error', async () => {
    serve({ [ALL]: new ApiError(500, 'Http.500', 'Server down.') })

    openPage()

    expect(await screen.findByText('Server down.')).toBeVisible()
  })

  it('given a category when the filters are applied then asks for that category and puts it in the address', async () => {
    const path = '/listings?category=Electronics&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()

    await user.selectOptions(filter('listings.browse.category'), 'Electronics')
    await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

    await filteredResultShown()
    expect(api.get).toHaveBeenCalledWith(path, expect.anything())
    expect(router.state.location.search).toBe('?category=Electronics')
  })

  it('given a condition when the filters are applied then asks for that condition and puts it in the address', async () => {
    const path = '/listings?condition=Good&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()

    await user.selectOptions(filter('listings.browse.condition'), 'Good')
    await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

    await filteredResultShown()
    expect(api.get).toHaveBeenCalledWith(path, expect.anything())
    expect(router.state.location.search).toBe('?condition=Good')
  })

  it('given a minimum price when the filters are applied then asks for listings from that price', async () => {
    const path = '/listings?minPrice=20&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()
    const raiseMin = screen.getByRole('button', { name: `${t('listings.browse.minPrice')} +` })

    await user.click(raiseMin)
    await user.click(raiseMin)
    await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

    await filteredResultShown()
    expect(api.get).toHaveBeenCalledWith(path, expect.anything())
    expect(router.state.location.search).toBe('?minPrice=20')
  })

  it('given a maximum price when the filters are applied then asks for listings up to that price', async () => {
    const path = '/listings?maxPrice=1990&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()

    await user.click(screen.getByRole('button', { name: `${t('listings.browse.maxPrice')} -` }))
    await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

    await filteredResultShown()
    expect(api.get).toHaveBeenCalledWith(path, expect.anything())
    expect(router.state.location.search).toBe('?maxPrice=1990')
  })

  it('given an order when the filters are applied then asks for that order and puts it in the address', async () => {
    const path = '/listings?sort=price_desc&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()

    await user.selectOptions(filter('listings.browse.order'), 'price_desc')
    await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

    await filteredResultShown()
    expect(api.get).toHaveBeenCalledWith(path, expect.anything())
    expect(router.state.location.search).toBe('?sort=price_desc')
  })

  it('given a search text when the search is sent then asks for the trimmed words and puts them in the address', async () => {
    const path = '/listings?search=calculator+casio&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()

    await user.type(screen.getByRole('searchbox', { name: t('listings.browse.search') }), '  calculator casio ')
    await user.click(screen.getByRole('button', { name: t('listings.browse.search') }))

    await filteredResultShown()
    expect(api.get).toHaveBeenCalledWith(path, expect.anything())
    expect(router.state.location.search).toBe('?search=calculator+casio')
  })

  it('given a search text when it is typed then the default order becomes relevance', async () => {
    serve({ [ALL]: results([]) })
    const { user } = openPage()
    await pageLoaded()

    await user.type(screen.getByRole('searchbox', { name: t('listings.browse.search') }), 'casio')

    expect(within(filter('listings.browse.order')).getByRole('option', { name: t('listings.sort.relevance') })).toBeInTheDocument()
    expect(within(filter('listings.browse.order')).getByRole('option', { name: t('listings.sort.newest') })).toHaveValue('newest')
  })

  it('given filters in the address when the page opens then fills the form, asks for them and counts them', async () => {
    const path = '/listings?category=Notes&condition=Worn&minPrice=50&maxPrice=300&sort=price_asc&page=1&pageSize=12'
    serve({ [path]: results([LISTING]) })

    openPage('/listings?category=Notes&condition=Worn&minPrice=50&maxPrice=300&sort=price_asc')

    await filteredResultShown()
    expect(filter('listings.browse.category')).toHaveValue('Notes')
    expect(filter('listings.browse.condition')).toHaveValue('Worn')
    expect(filter('listings.browse.order')).toHaveValue('price_asc')
    expect(screen.getByRole('slider', { name: t('listings.browse.minPrice') })).toHaveValue('50')
    expect(screen.getByRole('slider', { name: t('listings.browse.maxPrice') })).toHaveValue('300')
    expect(screen.getByRole('button', { name: t('listings.browse.filtersShowCount', { count: 3 }) })).toBeInTheDocument()
  })

  it('given applied filters when the member resets them then clears the form and the address and asks for every listing', async () => {
    serve({ [ALL]: results([]), '/listings?category=Electronics&condition=Good&sort=price_asc&page=1&pageSize=12': results([LISTING]) })
    const { user, router } = openPage('/listings?category=Electronics&condition=Good&sort=price_asc')
    await filteredResultShown()

    await user.click(screen.getByRole('button', { name: t('listings.browse.reset') }))

    expect(await screen.findByText(t('listings.browse.noneTitle'))).toBeVisible()
    expect(router.state.location.search).toBe('')
    expect(filter('listings.browse.category')).toHaveValue('')
    expect(filter('listings.browse.condition')).toHaveValue('')
    expect(filter('listings.browse.order')).toHaveValue('')
    expect(api.get).toHaveBeenLastCalledWith(ALL, expect.anything())
  })

  it('given the english site when the page opens then asks for the english titles', async () => {
    serve({ [`${ALL}&lang=en`]: results([]) })

    renderPage(<BrowsePage />, { route: '/listings', language: 'en' })

    expect(await screen.findByText(t('listings.browse.noneTitle'))).toBeVisible()
    expect(api.get).toHaveBeenCalledWith(`${ALL}&lang=en`, expect.anything())
  })
})
