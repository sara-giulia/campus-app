import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { Badge, VerifiedBadge } from '../../app/ui'
import { formatPrice, photoSrc, shownPhotos, type GetListingPhotosResponse, type PhotoItem } from './publicTypes'
import { useCategories } from './categories'
import { categoryIllustration } from '../../shared/illustrations'
import { PhotoWithFallback } from '../../shared/PhotoWithFallback'
import { CONDITION_LABELS, type Category, type Condition, type SearchMatch } from './types'
import { useT } from '../../i18n/LanguageContext'

interface CardListing {
  id: string
  title: string
  category: Category
  condition: Condition
  price: number
  match?: SearchMatch | null
  // Only the browse lists know it (GET /listings); the other grids leave it out.
  isPromoted?: boolean
  // The cover's thumbnail URL when the API already sent it (the public profile): null means no photo, and
  // the card does not ask for the photos. Left out, the card loads the listing's photos itself.
  coverPhotoUrl?: string | null
  // The seller has the Student-verified badge (API: sellerStudentVerified on each ListingSummary).
  // Only the browse lists send it (GET /listings); other grids leave it out and the badge is not shown.
  sellerStudentVerified?: boolean
}

// A listing in a grid: the first photo (or a coloured tile with the category), title, price.
// In the search results, a listing found only by meaning (its title does not have the words) is marked.
// A photo that fails to load is replaced by the category illustration.
export function ListingCard({ listing }: { listing: CardListing }) {
  const t = useT()
  const { labelOf } = useCategories()
  const [fetchedCover, setCover] = useState<PhotoItem | null>(null)
  const known = listing.coverPhotoUrl !== undefined
  const coverUrl = known ? (listing.coverPhotoUrl ?? null) : (fetchedCover?.thumbnailUrl ?? null)
  const cover = known ? null : fetchedCover

  useEffect(() => {
    if (known) return
    const controller = new AbortController()
    api
      .get<GetListingPhotosResponse>(`/listings/${listing.id}/photos`, { signal: controller.signal, auth: false })
      .then((data) => setCover(shownPhotos(data.items)[0] ?? null))
      .catch(() => setCover(null))
    return () => controller.abort()
  }, [listing.id, known])

  const illustration = (
    <>
      <img className="lcard__art" src={categoryIllustration(listing.category)} alt="" loading="lazy" />
      <span>{labelOf(listing.category)}</span>
    </>
  )

  return (
    <Link to={`/listings/${listing.id}`} className="lcard">
      <div className={`lcard__image lcard__image--${listing.category.toLowerCase()}`}>
        {coverUrl ? <PhotoWithFallback src={photoSrc(coverUrl)} loading="lazy" fallback={illustration} /> : illustration}
        {cover?.isGenerated && <span className="generated-badge">{t('listings.card.aiGenerated')}</span>}
        {listing.isPromoted && <span className="promoted-badge">{t('listings.card.promoted')}</span>}
      </div>
      <div className="lcard__body">
        <h3 className="lcard__title">{listing.title}</h3>
        <p className="lcard__price">{formatPrice(listing.price)}</p>
        <p className="lcard__meta">
          {labelOf(listing.category)} · {CONDITION_LABELS[listing.condition]}
        </p>
        {listing.sellerStudentVerified && (
          <p className="lcard__verified">
            <VerifiedBadge size="sm" />
          </p>
        )}
        {listing.match === 'Meaning' && (
          <p className="lcard__match">
            <Badge tone="accent">{t('listings.card.byMeaning')}</Badge>
          </p>
        )}
      </div>
    </Link>
  )
}

export function ListingGrid({ listings }: { listings: CardListing[] }) {
  return (
    <div className="lgrid">
      {listings.map((l) => (
        <ListingCard key={l.id} listing={l} />
      ))}
    </div>
  )
}
