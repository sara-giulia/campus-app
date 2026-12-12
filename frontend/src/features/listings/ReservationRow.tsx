import { Link } from 'react-router'
import { Alert, Badge, Button } from '../../app/ui'
import { formatRon } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { ReviewForm } from '../reviews/ReviewForm'
import { ReservationThumb } from './ReservationThumb'
import { formatReservationDate, reservationTone } from './reservationUtils'
import { RESERVATION_STATUS_LABELS, type MyReservationItem } from './types'

type Props = {
  reservation: MyReservationItem
  cancellingId: string | null
  rowError: string | null
  reviewingId: string | null
  onAskCancel: (reservation: MyReservationItem) => void
  onStartReview: (reservationId: string) => void
  onCancelReview: () => void
  onReviewed: (reservationId: string) => void
}

// One reservation on the buyer's /my/reservations list: thumb, title, status + price + dates,
// the right-hand action buttons and the inline review form or row error when they are open.
export function ReservationRow({
  reservation,
  cancellingId,
  rowError,
  reviewingId,
  onAskCancel,
  onStartReview,
  onCancelReview,
  onReviewed,
}: Props) {
  const t = useT()
  const cancelling = cancellingId === reservation.reservationId
  const reviewing = reviewingId === reservation.reservationId

  return (
    <article className="listing-row">
      <ReservationThumb listingId={reservation.listingId} />
      <div>
        <h2 className="listing-row__title">
          <Link to={`/listings/${reservation.listingId}`} className="listing-row__title-link">
            {reservation.listingTitle}
          </Link>
        </h2>
        <div className="listing-row__meta">
          <Badge tone={reservationTone(reservation.status)}>{RESERVATION_STATUS_LABELS[reservation.status]}</Badge>
          {reservation.agreedPrice !== null && reservation.agreedPrice !== reservation.price ? (
            <>
              <span className="listing-row__price">{formatRon(reservation.agreedPrice)}</span>
              <span>
                {t('myReservations.negotiated', { price: formatRon(reservation.price) })}
              </span>
            </>
          ) : (
            <span className="listing-row__price">{formatRon(reservation.price)}</span>
          )}
          <span>·</span>
          <span>{t('myReservations.reservedOn', { date: formatReservationDate(reservation.createdAt) })}</span>
          <span>·</span>
          <span>{t('myReservations.expiresOn', { date: formatReservationDate(reservation.expiresAt) })}</span>
        </div>
      </div>
      <div className="listing-row__actions">
        {reservation.status === 'Active' && (
          <Button
            variant="danger"
            size="sm"
            disabled={cancelling}
            loading={cancelling}
            onClick={() => onAskCancel(reservation)}
          >
            {cancelling ? t('myReservations.cancelling') : t('myReservations.cancel')}
          </Button>
        )}
        {reservation.status === 'Completed' && !reservation.reviewed && !reviewing && (
          <Button variant="secondary" size="sm" onClick={() => onStartReview(reservation.reservationId)}>
            {t('myReservations.review')}
          </Button>
        )}
        {reservation.status === 'Completed' && reservation.reviewed && <Badge tone="neutral">{t('myReservations.reviewSent')}</Badge>}
      </div>
      {reviewing && (
        <div className="listing-row__inline-error">
          <ReviewForm
            listingId={reservation.listingId}
            listingTitle={reservation.listingTitle}
            onCancel={onCancelReview}
            onReviewed={() => onReviewed(reservation.reservationId)}
          />
        </div>
      )}
      {rowError && (
        <div className="listing-row__inline-error">
          <Alert tone="error">{rowError}</Alert>
        </div>
      )}
    </article>
  )
}
