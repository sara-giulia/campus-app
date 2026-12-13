import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { useAuth } from '../../app/auth/AuthContext'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { useLanguage } from '../../i18n/LanguageContext'
import {
  shownPhotos,
  type GetListingPhotosResponse,
  type GetMyFavoritesResponse,
  type GetSimilarListingsResponse,
  type PhotoItem,
  type PublicProfile,
  type SimilarListingItem,
} from './publicTypes'
import { type GetMyReservationsResponse, type ListingDetail, type MyReservationItem } from './types'
import { recordListingView } from './views'

// Everything the ListingPage reads from the API: the listing itself, its photos, the seller profile,
// the four similar listings, the viewer's favorite flag and — on a sold listing — their completed
// purchase (gives the agreed price and whether they may review the seller). One view is recorded
// per visit through the dedicated endpoint; a failed POST never breaks the page.
export function useListingData(id: string) {
  const { user } = useAuth()
  const { language } = useLanguage()

  const [listing, setListing] = useState<ListingDetail | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [photos, setPhotos] = useState<PhotoItem[]>([])
  const [seller, setSeller] = useState<PublicProfile | null>(null)
  const [similar, setSimilar] = useState<SimilarListingItem[]>([])
  const [favorite, setFavorite] = useState(false)
  const [purchase, setPurchase] = useState<MyReservationItem | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetListingPhotosResponse>(`/listings/${id}/photos`, { signal: controller.signal, auth: false })
      .then((data) => setPhotos(shownPhotos(data.items)))
      .catch(() => setPhotos([]))
    return () => controller.abort()
  }, [id])

  useEffect(() => {
    const controller = new AbortController()
    const signal = controller.signal

    api
      .get<ListingDetail>(`/listings/${id}`, { signal, auth: false })
      .then((data) => {
        setListing(data)
        api
          .get<PublicProfile>(`/members/${data.sellerId}/profile`, { signal, auth: false })
          .then(setSeller)
          .catch(() => setSeller(null))
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setLoadError(errorMessage(err))
      })
    api
      .get<GetSimilarListingsResponse>(`/listings/${id}/similar${language === 'en' ? '?lang=en' : ''}`, { signal })
      // Four, one full row of the grid.
      .then((data) => setSimilar(data.items.slice(0, 4)))
      .catch(() => setSimilar([]))

    return () => controller.abort()
  }, [id, language])

  // One view per visit, counted by the API (unique per viewer and day; not the seller's). The listing
  // itself may come from the cache, so the page tells the API. Never blocks or shows an error.
  useEffect(() => {
    recordListingView(id)
  }, [id])

  const sold = listing?.status === 'Sold'
  const isSeller = user !== null && listing !== null && user.id === listing.sellerId
  useEffect(() => {
    if (!user || !sold || isSeller) return
    const controller = new AbortController()
    api
      .get<GetMyReservationsResponse>('/members/me/reservations', { signal: controller.signal })
      .then((data) => setPurchase(data.items.find((r) => r.listingId === id && r.status === 'Completed') ?? null))
      .catch(() => setPurchase(null))
    return () => controller.abort()
  }, [id, user, sold, isSeller])

  // Is it in my favorites? There is no single-listing check, so look in the first 100 favorites.
  useEffect(() => {
    if (!user) return
    const controller = new AbortController()
    api
      .get<GetMyFavoritesResponse>('/members/me/favorites?pageSize=100', { signal: controller.signal })
      .then((data) => setFavorite(data.items.some((f) => f.listingId === id)))
      .catch(() => setFavorite(false))
    return () => controller.abort()
  }, [id, user])

  return {
    listing,
    setListing,
    loadError,
    photos,
    seller,
    similar,
    favorite,
    setFavorite,
    purchase,
    setPurchase,
    isSeller,
  }
}
