import { useState } from 'react'
import { Badge, Button, Card } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { ReviewForm } from '../reviews/ReviewForm'
import { formatPrice } from './publicTypes'
import type { ListingDetail, MyReservationItem } from './types'

type Props = {
  listing: ListingDetail
  purchase: MyReservationItem
  initialReviewing: boolean
  onPurchaseChange: (purchase: MyReservationItem) => void
  onReviewSent: () => void
}

// The sold-listing card for the buyer of record: shows the agreed price and, if they haven't
// reviewed yet, a review form. Opened automatically when the page is hit with ?review=1 (the
// link in the ListingSold notification).
export function ListingSoldBuyerCard({ listing, purchase, initialReviewing, onPurchaseChange, onReviewSent }: Props) {
  const t = useT()
  const [reviewing, setReviewing] = useState(initialReviewing)

  return (
    <Card className="listing-page__actions">
      <p className="listing-page__sold-for">
        {t('listingPage.soldFor', { price: formatPrice(purchase.agreedPrice ?? purchase.price) })}
      </p>
      {!purchase.reviewed && !reviewing && (
        <div className="listing-page__buttons">
          <Button onClick={() => setReviewing(true)}>{t('listingPage.leaveReview')}</Button>
        </div>
      )}
      {!purchase.reviewed && reviewing && (
        <ReviewForm
          listingId={listing.id}
          listingTitle={listing.title}
          onCancel={() => setReviewing(false)}
          onReviewed={() => {
            setReviewing(false)
            onPurchaseChange({ ...purchase, reviewed: true })
            onReviewSent()
          }}
        />
      )}
      {purchase.reviewed && <Badge tone="neutral">{t('myReservations.reviewSent')}</Badge>}
    </Card>
  )
}
