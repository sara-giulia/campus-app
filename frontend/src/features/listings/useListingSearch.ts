import { useEffect, useMemo, useState } from 'react'
import { useSearchParams } from 'react-router'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { useLanguage } from '../../i18n/LanguageContext'
import { haversineKm, useGeolocation } from '../pickup-points/distance'
import { usePickupPoints } from '../pickup-points/pickupPoints'
import { buildQuery, readForm, type BrowseFormState } from './browseForm'
import type { GetListingsResponse, ListingSummary } from './types'

// The data side of /listings: reads the filters from the address, fetches the current page and
// — when "closest" is on — sorts the returned items by haversine distance to the viewer's
// browser geolocation (client-side, the coordinates never leave the browser). Returns the
// current filters as form state (so the aside can edit them), the fetched page, any load error,
// the sorted items and the geolocation status so the hints can tell the viewer what is going on.
export function useListingSearch() {
  const { language } = useLanguage()
  const [params, setParams] = useSearchParams()
  const page = Math.max(1, Number(params.get('page')) || 1)

  const [form, setForm] = useState<BrowseFormState>(() => readForm(params))
  const [data, setData] = useState<GetListingsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [closestOn, setClosestOn] = useState(false)

  // On the English site the cards show the cached English titles (the API keeps the original when there is none).
  const query = buildQuery(params, page) + (language === 'en' ? '&lang=en' : '')
  const { points: pickupPoints } = usePickupPoints()
  const activePickupPoints = pickupPoints.filter((p) => p.isActive)
  const geo = useGeolocation(closestOn)

  // Client-side sort by distance: map each listing to its pickup point (if any) and the
  // haversine distance between that point and the viewer's current location. Listings
  // without a pickup point, or whose point is not in the cache yet, come last in their
  // original order.
  const sortedItems = useMemo<ListingSummary[]>(() => {
    const items = data?.items ?? []
    if (!closestOn || geo.status !== 'ready' || geo.coords === null) return items
    const viewer = geo.coords
    const byId = new Map(pickupPoints.map((p) => [p.id, p]))
    return items
      .map((listing, index): { listing: ListingSummary; distance: number; index: number } => {
        const point = listing.pickupPointId ? byId.get(listing.pickupPointId) ?? null : null
        const distance = point
          ? haversineKm(viewer, { latitude: point.latitude, longitude: point.longitude })
          : Number.POSITIVE_INFINITY
        return { listing, distance, index }
      })
      .sort((a, b) => (a.distance - b.distance) || (a.index - b.index))
      .map((entry) => entry.listing)
  }, [data, closestOn, geo, pickupPoints])

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetListingsResponse>(`/listings?${query}`, { signal: controller.signal })
      .then((result) => {
        setData(result)
        setError(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
  }, [query])

  return {
    params,
    setParams,
    page,
    form,
    setForm,
    data,
    error,
    sortedItems,
    closestOn,
    setClosestOn,
    activePickupPoints,
    geo,
  }
}
