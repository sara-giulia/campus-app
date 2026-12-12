import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { categoryIllustration } from '../../shared/illustrations'
import { PhotoWithFallback } from '../../shared/PhotoWithFallback'
import { photoSrc, type GetListingPhotosResponse, type PhotoItem } from './publicTypes'

// Cover photo for a reservation row: client-side fetch of the listing's photos (same endpoint the
// ListingCard uses). There is no coverPhotoUrl on the reservations response, so it is loaded here
// rather than extending the API (which would touch many integration tests).
export function ReservationThumb({ listingId }: { listingId: string }) {
  const [cover, setCover] = useState<PhotoItem | null>(null)
  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetListingPhotosResponse>(`/listings/${listingId}/photos`, { signal: controller.signal, auth: false })
      .then((data) => setCover(data.items[0] ?? null))
      .catch(() => setCover(null))
    return () => controller.abort()
  }, [listingId])
  const art = (
    <img className="listing-row__thumb listing-row__thumb--art" src={categoryIllustration('other')} alt="" loading="lazy" />
  )
  if (!cover) return art
  return <PhotoWithFallback className="listing-row__thumb" src={photoSrc(cover.thumbnailUrl)} loading="lazy" fallback={art} />
}
