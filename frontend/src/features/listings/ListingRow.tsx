import type { MouseEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { Alert } from '../../app/ui'
import { categoryIllustration } from '../../shared/illustrations'
import { PhotoWithFallback } from '../../shared/PhotoWithFallback'
import { ListingRowActions, type RowActions, type RowBusy } from './ListingRowActions'
import { ListingRowMeta } from './ListingRowMeta'
import { ListingStats } from './ListingStats'
import { rowTarget, type MyListingItem } from './myListings'
import { photoSrc } from './photoSrc'
import type { Category } from './types'

// A click on a button, a link or the open statistics does its own thing; anywhere else the row opens the listing.
const OWN_CLICK = 'a, button, input, textarea, select, label, .listing-row__stats, .listing-row__inline-error, dialog'

type Props = {
  listing: MyListingItem
  labelOf: (category: Category) => string
  busy: RowBusy
  statsOpen: boolean
  error: string | null | undefined
  actions: RowActions
}

function RowThumbnail({ listing }: { listing: MyListingItem }) {
  const art = (
    <img
      className="listing-row__thumb listing-row__thumb--art"
      src={categoryIllustration(listing.category ?? '')}
      alt=""
      loading="lazy"
    />
  )
  if (!listing.coverPhotoUrl) return art
  return <PhotoWithFallback className="listing-row__thumb" src={photoSrc(listing.coverPhotoUrl)} loading="lazy" fallback={art} />
}

// One listing of the seller: photo, title, details, buttons, and below them the statistics or the error.
export function ListingRow({ listing, labelOf, busy, statsOpen, error, actions }: Props) {
  const navigate = useNavigate()
  const open = (event: MouseEvent<HTMLElement>) => {
    if ((event.target as HTMLElement).closest(OWN_CLICK)) return
    navigate(rowTarget(listing))
  }
  const soldClass = listing.status === 'Sold' ? ' listing-row--sold' : ''

  return (
    <article className={`listing-row listing-row--link${soldClass}`} onClick={open}>
      <RowThumbnail listing={listing} />
      <div>
        <h2 className="listing-row__title">
          <Link to={rowTarget(listing)} className="listing-row__title-link">
            {listing.title}
          </Link>
        </h2>
        <ListingRowMeta listing={listing} labelOf={labelOf} />
      </div>
      <ListingRowActions listing={listing} busy={busy} statsOpen={statsOpen} actions={actions} />
      {statsOpen && (
        <div className="listing-row__stats">
          <ListingStats listingId={listing.id} />
        </div>
      )}
      {error && (
        <div className="listing-row__inline-error">
          <Alert tone="error">{error}</Alert>
        </div>
      )}
    </article>
  )
}
