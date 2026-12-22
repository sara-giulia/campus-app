import { useState } from 'react'
import { Alert, ButtonLink, ConfirmDialog, EmptyState, Loading, PageHeader } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { ReservationRow } from './ReservationRow'
import { useMyReservations } from './useMyReservations'
import type { MyReservationItem } from './types'
import './listings.css'

// GET /api/v1/members/me/reservations returns the reservations the current user
// MADE (buyer side). There is no endpoint that lists the reservations received
// on the current user's own listings, so this page is buyer-side only; the
// seller-side "confirm sale" / "cancel buyer's reservation" flow is called out
// as a gap in the end-of-task notes.
export function MyReservationsPage() {
  const t = useT()
  const { items, loadError, cancellingId, rowError, cancel, markReviewed } = useMyReservations()
  // The reservation whose cancel waits for the in-app confirmation, if any.
  const [confirmingCancel, setConfirmingCancel] = useState<MyReservationItem | null>(null)
  // The completed purchase whose review form is open, if any.
  const [reviewingId, setReviewingId] = useState<string | null>(null)

  if (items === null && loadError === null) return <Loading text={t('myReservations.loading')} />

  if (loadError) {
    return (
      <div className="listings-page">
        <PageHeader eyebrow={t('myListings.eyebrow')} title={t('myReservations.title')} />
        <Alert tone="error">{loadError}</Alert>
      </div>
    )
  }

  const all =
    items ??
    /* v8 ignore next */
    []

  return (
    <div className="listings-page">
      <PageHeader eyebrow={t('myListings.eyebrow')} title={t('myReservations.title')} lead={t('myReservations.lead')} />

      {all.length === 0 ? (
        <EmptyState
          illustration={EMPTY_ILLUSTRATION}
          title={t('myReservations.emptyTitle')}
          action={<ButtonLink to="/listings">{t('messages.emptyAction')}</ButtonLink>}
        >
          {t('myReservations.emptyText')}
        </EmptyState>
      ) : (
        <div className="listings-list">
          {all.map((reservation) => (
            <ReservationRow
              key={reservation.reservationId}
              reservation={reservation}
              cancellingId={cancellingId}
              rowError={rowError[reservation.reservationId] ?? null}
              reviewingId={reviewingId}
              onAskCancel={setConfirmingCancel}
              onStartReview={setReviewingId}
              onCancelReview={() => setReviewingId(null)}
              onReviewed={(id) => {
                setReviewingId(null)
                markReviewed(id)
              }}
            />
          ))}
        </div>
      )}
      {confirmingCancel && (
        <ConfirmDialog
          message={t('myReservations.confirmCancel', { title: confirmingCancel.listingTitle })}
          confirmText={t('myReservations.cancel')}
          cancelText={t('confirmDialog.cancel')}
          tone="danger"
          onConfirm={() => {
            const reservation = confirmingCancel
            setConfirmingCancel(null)
            void cancel(reservation)
          }}
          onCancel={() => setConfirmingCancel(null)}
        />
      )}
    </div>
  )
}
