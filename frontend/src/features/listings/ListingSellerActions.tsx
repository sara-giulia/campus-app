import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { Button, ButtonLink, Card } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { ConfirmSaleButton } from './ConfirmSaleButton'
import { PickupQrDialog } from './PickupQrDialog'
import type { ListingDetail } from './types'

type Props = {
  listing: ListingDetail
  busy: string | null
  onPromote: () => void
  onSaleConfirmed: (listing: ListingDetail) => void
}

// GET /members/me/listings: only what we need to look up the active reservation id for the QR dialog
// (the detail endpoint does not include it; the row in "My listings" already does).
interface MyListingsReservation {
  items: { id: string; reservationId: string | null }[]
}

// Seller-only actions on a single listing: promote (Active), confirm the sale (Reserved) and edit.
// Reserved listings get two confirmation paths — the classic "Confirmă vânzarea" button and a new QR
// code the buyer scans at the handoff. Both go through Listing.ConfirmSale on the server, so one
// supersedes the other if they race; the UI only shows whichever the seller clicks.
export function ListingSellerActions({ listing, busy, onPromote, onSaleConfirmed }: Props) {
  const t = useT()
  const [showQr, setShowQr] = useState(false)
  const [reservationId, setReservationId] = useState<string | null>(null)

  useEffect(() => {
    if (listing.status !== 'Reserved') return undefined
    const controller = new AbortController()
    api
      .get<MyListingsReservation>('/members/me/listings', { signal: controller.signal })
      .then((mine) => setReservationId(mine.items.find((l) => l.id === listing.id)?.reservationId ?? null))
      .catch(() => setReservationId(null))
    return () => controller.abort()
  }, [listing.id, listing.status])

  return (
    <Card className="listing-page__actions">
      <p>{t('listingPage.yours')}</p>
      <div className="listing-page__buttons">
        {listing.status === 'Active' && (
          <Button onClick={onPromote} loading={busy === 'promote'}>
            {busy === 'promote' ? t('myListings.promoting') : t('myListings.promote')}
          </Button>
        )}
        {listing.status === 'Reserved' && (
          <>
            <ConfirmSaleButton
              listingId={listing.id}
              title={listing.title}
              onConfirmed={async () => {
                onSaleConfirmed(await api.get<ListingDetail>(`/listings/${listing.id}`))
              }}
            />
            {reservationId && (
              <Button variant="secondary" onClick={() => setShowQr(true)}>
                {t('pickupQr.open')}
              </Button>
            )}
          </>
        )}
        <ButtonLink to={`/my/listings/${listing.id}/edit`} variant="secondary">
          {t('listingPage.edit')}
        </ButtonLink>
      </div>
      {showQr && reservationId && <PickupQrDialog listingId={listing.id} reservationId={reservationId} onClose={() => setShowQr(false)} />}
    </Card>
  )
}
