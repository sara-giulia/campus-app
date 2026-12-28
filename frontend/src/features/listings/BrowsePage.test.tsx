import { screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import type { TKey } from '../../i18n/ro'
import { reloadPickupPoints } from '../pickup-points/pickupPoints'
import type { GetPickupPointsResponse, PickupPoint } from '../pickup-points/types'
import { BrowsePage } from './BrowsePage'
import { PRICE_MAX } from './browseForm'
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
function serve(listings: Record<string, GetListingsResponse | GetPickupPointsResponse | GetListingPhotosResponse | Error>) {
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

  it('given the "verified sellers only" checkbox when the filters are applied then asks for the flag and puts it in the address', async () => {
    const path = '/listings?verifiedSellerOnly=true&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()

    await user.click(screen.getByRole('checkbox', { name: t('listings.browse.verifiedSellersLabel') }))
    await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

    await filteredResultShown()
    expect(api.get).toHaveBeenCalledWith(path, expect.anything())
    expect(router.state.location.search).toBe('?verifiedSellerOnly=true')
  })

  it('given "verified sellers only" is ticked and then unticked when the filters are applied then drops the flag', async () => {
    const path = '/listings?verifiedSellerOnly=true&page=1&pageSize=12'
    serveFiltered(path)
    const { user, router } = openPage()
    await pageLoaded()
    const checkbox = screen.getByRole('checkbox', { name: t('listings.browse.verifiedSellersLabel') })

    await user.click(checkbox)
    await user.click(checkbox)
    await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

    expect(router.state.location.search).toBe('')
  })

  it('given "verified sellers only" is already in the address when the page opens then counts it among the active filters', async () => {
    const path = '/listings?verifiedSellerOnly=true&page=1&pageSize=12'
    serve({ [path]: results([LISTING]) })

    openPage('/listings?verifiedSellerOnly=true')

    await filteredResultShown()
    expect(screen.getByRole('button', { name: t('listings.browse.filtersShowCount', { count: 1 }) })).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: t('listings.browse.verifiedSellersLabel') })).toBeChecked()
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

  describe('location, pagination and closest sort', () => {
    // Each case sets its own geolocation; between cases we clear it so the previous stub does not
    // decide the next hook's status. The browse tests above never toggle "closest", so this is a no-op for them.
    beforeEach(() => {
      Object.defineProperty(navigator, 'geolocation', { value: undefined, configurable: true })
    })

    function setGeolocation(impl: Pick<Geolocation, 'getCurrentPosition'> | undefined): void {
      Object.defineProperty(navigator, 'geolocation', { value: impl, configurable: true })
    }

    function pickup(id: string, latitude: number, longitude: number, name: string): PickupPoint {
      return { id, name, kind: 'Dorm', latitude, longitude, isActive: true }
    }

    it('given a pickup point when the filters are applied then asks for that point and puts it in the address', async () => {
      const points: GetPickupPointsResponse = { items: [pickup('p-1', 47.16, 27.6, 'Cămin T1')], count: 1 }
      const path = '/listings?pickupPointId=p-1&page=1&pageSize=12'
      serve({ [ALL]: results([]), '/pickup-points': points, [path]: results([LISTING]) })
      await reloadPickupPoints()
      const { user, router } = openPage()
      await pageLoaded()

      await user.selectOptions(filter('pickupPoints.browse.filterLabel'), 'p-1')
      await user.click(screen.getByRole('button', { name: t('listings.browse.apply') }))

      await filteredResultShown()
      expect(api.get).toHaveBeenCalledWith(path, expect.anything())
      expect(router.state.location.search).toBe('?pickupPointId=p-1')
    })

    it('given many pages when the viewer opens the next one then asks for that page, scrolls up and puts it in the address', async () => {
      const many: GetListingsResponse = { items: [LISTING], count: 1, totalCount: 25, page: 1, pageSize: 12 }
      const empty: GetListingsResponse = { items: [], count: 0, totalCount: 25, page: 2, pageSize: 12 }
      const page2 = '/listings?page=2&pageSize=12'
      serve({ [ALL]: many, [page2]: empty })
      const scrollTo = vi.spyOn(window, 'scrollTo').mockImplementation(() => {})
      const { user, router } = openPage()
      await filteredResultShown()

      await user.click(screen.getByRole('button', { name: '2' }))

      await waitFor(() => expect(api.get).toHaveBeenCalledWith(page2, expect.anything()))
      expect(router.state.location.search).toBe('?page=2')
      expect(scrollTo).toHaveBeenCalledWith({ top: 0, behavior: 'smooth' })
    })

    it('given a result found only by meaning when the page loads then shows the "found by meaning" hint', async () => {
      const path = '/listings?search=casio&page=1&pageSize=12'
      serve({ [path]: results([{ ...LISTING, match: 'Meaning' }]) })

      openPage('/listings?search=casio')

      await filteredResultShown()
      expect(screen.getByText(t('listings.browse.meaningHint'))).toBeVisible()
    })

    it('given the phone filters button when the viewer taps it then the sidebar opens and the label changes', async () => {
      serve({ [ALL]: results([]) })
      const { user } = openPage()
      await pageLoaded()
      const toggle = screen.getByRole('button', { name: t('listings.browse.filtersShow') })
      expect(toggle).toHaveAttribute('aria-expanded', 'false')

      await user.click(toggle)

      expect(toggle).toHaveAttribute('aria-expanded', 'true')
      expect(screen.getByRole('button', { name: t('listings.browse.filtersClose') })).toBe(toggle)
    })

    it('given a request aborted by a new filter when the address changes then does not show an error', async () => {
      // A new filter cancels the in-flight request (controller.abort()); the hook ignores that rejection.
      const changed = '/listings?category=Notes&page=1&pageSize=12'
      // Stay pending until the signal aborts, then reject as AbortError.
      vi.mocked(api.get).mockImplementation((path: string, options?: { signal?: AbortSignal }) => {
        if (path === ALL) {
          return new Promise((_, reject) => {
            options?.signal?.addEventListener('abort', () => {
              reject(new DOMException('aborted', 'AbortError'))
            })
          })
        }
        if (path === changed) return Promise.resolve(results([LISTING]))
        if (path === '/categories') return Promise.resolve(CATEGORIES)
        if (path === '/pickup-points') return Promise.resolve(NO_POINTS)
        if (path === '/listings/l-1/photos') return Promise.resolve(NO_PHOTOS)
        return Promise.reject(new Error(`No answer for ${path}`))
      })
      const { router } = openPage()

      // Change the address: the cleanup aborts the first request; the second one succeeds.
      await router.navigate('/listings?category=Notes')

      await filteredResultShown()
      // Even though the first request rejected as aborted, no error shows.
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('given invalid prices in the address when the page opens then the slider falls back to its ends', async () => {
      const path = '/listings?minPrice=abc&maxPrice=xyz&page=1&pageSize=12'
      serve({ [path]: results([]) })

      openPage('/listings?minPrice=abc&maxPrice=xyz')

      await pageLoaded()
      expect(screen.getByRole('slider', { name: t('listings.browse.minPrice') })).toHaveValue('0')
      expect(screen.getByRole('slider', { name: t('listings.browse.maxPrice') })).toHaveValue(String(PRICE_MAX))
    })

    it('given no browser geolocation when the viewer asks for the closest then shows the unavailable hint', async () => {
      serve({ [ALL]: results([LISTING]) })
      const { user } = openPage()
      await filteredResultShown()

      await user.click(screen.getByRole('checkbox', { name: t('pickupPoints.browse.sortClosest') }))

      expect(await screen.findByText(t('pickupPoints.distance.unavailable'))).toBeVisible()
    })

    it('given a denied geolocation when the viewer asks for the closest then shows the denied hint', async () => {
      setGeolocation({
        getCurrentPosition: (_success, error) => {
          error?.({ code: 1, PERMISSION_DENIED: 1, POSITION_UNAVAILABLE: 2, TIMEOUT: 3, message: 'no' } as GeolocationPositionError)
        },
      })
      serve({ [ALL]: results([LISTING]) })
      const { user } = openPage()
      await filteredResultShown()

      await user.click(screen.getByRole('checkbox', { name: t('pickupPoints.browse.sortClosest') }))

      expect(await screen.findByText(t('pickupPoints.distance.denied'))).toBeVisible()
    })

    it('given a pending geolocation when the viewer asks for the closest then shows the checking hint', async () => {
      setGeolocation({ getCurrentPosition: () => {} })
      serve({ [ALL]: results([LISTING]) })
      const { user } = openPage()
      await filteredResultShown()

      await user.click(screen.getByRole('checkbox', { name: t('pickupPoints.browse.sortClosest') }))

      expect(await screen.findByText(t('pickupPoints.distance.checking'))).toBeVisible()
    })

    it('given a ready geolocation when the viewer asks for the closest then sorts the results by distance', async () => {
      setGeolocation({
        getCurrentPosition: (success) => {
          success({ coords: { latitude: 47.16, longitude: 27.6 } } as GeolocationPosition)
        },
      })
      const points: GetPickupPointsResponse = {
        items: [pickup('p-near', 47.16, 27.6, 'Aproape'), pickup('p-far', 47.8, 27.6, 'Departe')],
        count: 2,
      }
      const far: ListingSummary = { ...LISTING, id: 'l-far', title: 'Calculator departe', pickupPointId: 'p-far' }
      const unknown: ListingSummary = { ...LISTING, id: 'l-unknown', title: 'Calculator loc necunoscut', pickupPointId: 'p-missing' }
      const near: ListingSummary = { ...LISTING, id: 'l-near', title: 'Calculator apropiat', pickupPointId: 'p-near' }
      const noPoint: ListingSummary = { ...LISTING, id: 'l-none', title: 'Calculator fără loc', pickupPointId: null }
      // Original order on the API: far, unknown (no matching point), near, noPoint (null point).
      // After sort: near (0 km), far (~71 km), then the two Infinity-distance listings in their original order.
      serve({
        [ALL]: results([far, unknown, near, noPoint]),
        '/pickup-points': points,
        '/listings/l-far/photos': NO_PHOTOS,
        '/listings/l-unknown/photos': NO_PHOTOS,
        '/listings/l-near/photos': NO_PHOTOS,
        '/listings/l-none/photos': NO_PHOTOS,
      })
      await reloadPickupPoints()
      const { user } = openPage()
      await screen.findAllByRole('link', { name: /Calculator/ })

      await user.click(screen.getByRole('checkbox', { name: t('pickupPoints.browse.sortClosest') }))

      expect(await screen.findByText(t('pickupPoints.browse.sortClosestHint'))).toBeVisible()
      const cards = screen.getAllByRole('link', { name: /Calculator/ })
      expect(cards.map((c) => c.textContent)).toEqual([
        expect.stringContaining('apropiat'),
        expect.stringContaining('departe'),
        expect.stringContaining('loc necunoscut'),
        expect.stringContaining('fără loc'),
      ])
    })
  })
})
