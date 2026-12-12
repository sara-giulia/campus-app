import { Link } from 'react-router'
import { Badge } from '../../app/ui'
import { formatDate, formatRon } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { expiryText, isPromoted, missingForPublish, statusTone, type MyListingItem } from './myListings'
import { CONDITION_LABELS, LISTING_STATUS_LABELS, type Category } from './types'

type Props = {
  listing: MyListingItem
  labelOf: (category: Category) => string
}

// The price agreed with the buyer (when it differs) and the buyer's name, for a reserved listing.
function ReservationMeta({ listing }: { listing: MyListingItem }) {
  const t = useT()
  if (listing.status !== 'Reserved') return null
  const { reservedPrice, reservedByName, reservationConversationId } = listing

  return (
    <>
      {reservedPrice !== null && reservedPrice !== listing.price && (
        <span>{t('myListings.reservedAt', { price: formatRon(reservedPrice) })}</span>
      )}
      {reservedByName && (
        <span>
          {t('myListings.reservedByPrefix')}{' '}
          {reservationConversationId ? (
            <Link to={`/messages/${reservationConversationId}`} className="listing-row__reserved-by">
              {reservedByName}
            </Link>
          ) : (
            <strong>{reservedByName}</strong>
          )}
        </span>
      )}
    </>
  )
}

function detailsOf({ category, condition }: MyListingItem, labelOf: Props['labelOf']): string[] {
  const details: string[] = []
  if (category !== null) details.push(labelOf(category))
  if (condition !== null) details.push(CONDITION_LABELS[condition])
  return details
}

// The line under the title: status, category, condition, price and what else matters for that status.
export function ListingRowMeta({ listing, labelOf }: Props) {
  const t = useT()
  const missing = listing.status === 'Draft' ? missingForPublish(listing) : []

  return (
    <div className="listing-row__meta">
      <Badge tone={statusTone(listing.status)}>{LISTING_STATUS_LABELS[listing.status]}</Badge>
      {detailsOf(listing, labelOf).map((text) => (
        <span key={text}>{text}</span>
      ))}
      {listing.price !== null && <span className="listing-row__price">{formatRon(listing.price)}</span>}
      {missing.length > 0 && <span>{t('myListings.missingFields', { fields: missing.join(', ') })}</span>}
      <ReservationMeta listing={listing} />
      {listing.status === 'Active' && listing.expiresAt && <span>{expiryText(listing.expiresAt)}</span>}
      {isPromoted(listing.promotedUntil) && (
        <Badge tone="accent">
          {t('myListings.promotedUntil', {
            date: formatDate(listing.promotedUntil!, { day: '2-digit', month: 'short' }),
          })}
        </Badge>
      )}
    </div>
  )
}
