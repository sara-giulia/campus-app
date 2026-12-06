import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { Alert, Badge, Button, ConfirmDialog, EmptyState, ButtonLink, Loading, PageHeader } from '../../app/ui'
import { EMPTY_ILLUSTRATION, categoryIllustration } from '../../shared/illustrations'
import { PhotoWithFallback } from '../../shared/PhotoWithFallback'
import { formatDate as formatLocalDate, formatRon } from '../../i18n/format'
import { ReviewForm } from '../reviews/ReviewForm'
import { placeReservationError } from './errors'
import { photoSrc, type GetListingPhotosResponse, type PhotoItem } from './publicTypes'
import {
  RESERVATION_STATUS_LABELS,
  type GetMyReservationsResponse,
  type MyReservationItem,
  type ReservationStatus,
} from './types'
import './listings.css'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

// GET /api/v1/members/me/reservations returns the reservations the current user
// MADE (buyer side). There is no endpoint that lists the reservations received
// on the current user's own listings, so this page is buyer-side only; the
// seller-side "confirm sale" / "cancel buyer's reservation" flow is called out
// as a gap in the end-of-task notes.

function reservationTone(status: ReservationStatus): 'neutral' | 'success' | 'warning' | 'danger' | 'accent' {
  switch (status) {
    case 'Active':
      return 'success'
    case 'Completed':
      return 'accent'
    case 'Expired':
      return 'warning'
    case 'Cancelled':
      return 'danger'
    default:
      return 'neutral'
  }
}

function formatDate(iso: string): string {
  const date = new Date(iso)
  return Number.isNaN(date.getTime())
    ? iso
    : formatLocalDate(date, { year: 'numeric', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })
}

// Cover photo for a reservation row: client-side fetch of the listing's photos (same endpoint the
// ListingCard uses). There is no coverPhotoUrl on the reservations response, so it is loaded here
// rather than extending the API (which would touch many integration tests).
function ReservationThumb({ listingId }: { listingId: string }) {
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

export function MyReservationsPage() {
  const t = useT()
  const [items, setItems] = useState<MyReservationItem[] | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [cancellingId, setCancellingId] = useState<string | null>(null)
  // The reservation whose cancel waits for the in-app confirmation, if any.
  const [confirmingCancel, setConfirmingCancel] = useState<MyReservationItem | null>(null)
  const [rowError, setRowError] = useState<Record<string, string | null>>({})
  // The completed purchase whose review form is open, if any.
  const [reviewingId, setReviewingId] = useState<string | null>(null)

  function markReviewed(reservationId: string) {
    setReviewingId(null)
    setItems((prev) => prev?.map((r) => (r.reservationId === reservationId ? { ...r, reviewed: true } : r)) ?? null)
  }

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetMyReservationsResponse>('/members/me/reservations', { signal: controller.signal })
      .then((data) => setItems(data.items))
      .catch((err: unknown) => {
        if (err instanceof DOMException && err.name === 'AbortError') return
        if (err instanceof ApiError) {
          setLoadError(err.code === 'Network.Unreachable' ? translate('common.networkUnreachable') : err.message)
        } else {
          setLoadError(translate('common.unexpectedError'))
        }
      })
    return () => controller.abort()
  }, [])

  async function reload() {
    try {
      const data = await api.get<GetMyReservationsResponse>('/members/me/reservations')
      setItems(data.items)
    } catch (err) {
      if (err instanceof ApiError) {
        setLoadError(err.code === 'Network.Unreachable' ? translate('common.networkUnreachable') : err.message)
      } else {
        setLoadError(translate('common.unexpectedError'))
      }
    }
  }

  // Runs after the buyer confirmed in the dialog; the row shows the progress and any error.
  async function handleCancel(reservation: MyReservationItem) {
    setCancellingId(reservation.reservationId)
    setRowError((prev) => ({ ...prev, [reservation.reservationId]: null }))
    try {
      await api.delete<void>(`/listings/${reservation.listingId}/reservations/${reservation.reservationId}`)
      await reload()
    } catch (err) {
      if (err instanceof ApiError) {
        setRowError((prev) => ({ ...prev, [reservation.reservationId]: placeReservationError(err) }))
      } else {
        setRowError((prev) => ({ ...prev, [reservation.reservationId]: translate('common.unexpectedError') }))
      }
    } finally {
      setCancellingId(null)
    }
  }

  if (items === null && loadError === null) return <Loading text={t('myReservations.loading')} />

  if (loadError) {
    return (
      <div className="listings-page">
        <PageHeader eyebrow={t('myListings.eyebrow')} title={t('myReservations.title')} />
        <Alert tone="error">{loadError}</Alert>
      </div>
    )
  }

  const all = items ?? []

  return (
    <div className="listings-page">
      <PageHeader
        eyebrow={t('myListings.eyebrow')}
        title={t('myReservations.title')}
        lead={t('myReservations.lead')}
      />

      {all.length === 0 ? (
        <EmptyState illustration={EMPTY_ILLUSTRATION} title={t('myReservations.emptyTitle')} action={<ButtonLink to="/listings">{t('messages.emptyAction')}</ButtonLink>}>{t('myReservations.emptyText')}</EmptyState>
      ) : (
        <div className="listings-list">
          {all.map((reservation) => (
            <article key={reservation.reservationId} className="listing-row">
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
                  <span>{t('myReservations.reservedOn', { date: formatDate(reservation.createdAt) })}</span>
                  <span>·</span>
                  <span>{t('myReservations.expiresOn', { date: formatDate(reservation.expiresAt) })}</span>
                </div>
              </div>
              <div className="listing-row__actions">
                {reservation.status === 'Active' && (
                  <Button
                    variant="danger"
                    size="sm"
                    disabled={cancellingId === reservation.reservationId}
                    loading={cancellingId === reservation.reservationId}
                    onClick={() => setConfirmingCancel(reservation)}
                  >
                    {cancellingId === reservation.reservationId ? t('myReservations.cancelling') : t('myReservations.cancel')}
                  </Button>
                )}
                {reservation.status === 'Completed' && !reservation.reviewed && reviewingId !== reservation.reservationId && (
                  <Button variant="secondary" size="sm" onClick={() => setReviewingId(reservation.reservationId)}>
                    {t('myReservations.review')}
                  </Button>
                )}
                {reservation.status === 'Completed' && reservation.reviewed && <Badge tone="neutral">{t('myReservations.reviewSent')}</Badge>}
              </div>
              {reviewingId === reservation.reservationId && (
                <div className="listing-row__inline-error">
                  <ReviewForm
                    listingId={reservation.listingId}
                    listingTitle={reservation.listingTitle}
                    onCancel={() => setReviewingId(null)}
                    onReviewed={() => markReviewed(reservation.reservationId)}
                  />
                </div>
              )}
              {rowError[reservation.reservationId] && (
                <div className="listing-row__inline-error">
                  <Alert tone="error">{rowError[reservation.reservationId]}</Alert>
                </div>
              )}
            </article>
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
            void handleCancel(reservation)
          }}
          onCancel={() => setConfirmingCancel(null)}
        />
      )}
    </div>
  )
}
