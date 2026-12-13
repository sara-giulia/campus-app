import { useState } from 'react'
import { api } from '../../api/client'
import { Alert, Button, ConfirmDialog } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { confirmSaleError } from './errors'
import './listings.css'

// GET /members/me/listings: only what this button needs from it.
interface MyListingsReservation {
  items: { id: string; reservationId: string | null }[]
}

interface Props {
  listingId: string
  title: string
  // The active reservation, when the caller already has it (My listings); left out, it is looked up.
  reservationId?: string | null
  size?: 'sm' | 'md'
  onConfirmed: () => void | Promise<void>
}

// "Confirmă vânzarea" on a Reserved listing, for its seller: asks first (ConfirmDialog, so a row of
// My listings is never squeezed), then
// POST /listings/{id}/reservations/{reservationId}/confirm, which marks the listing Sold.
// A sale is always confirmed on the active reservation: a listing that is not reserved cannot be sold.
export function ConfirmSaleButton({ listingId, title, reservationId, size = 'md', onConfirmed }: Props) {
  const t = useT()
  const [asking, setAsking] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function findReservation(): Promise<string | null> {
    if (reservationId !== undefined) return reservationId
    const mine = await api.get<MyListingsReservation>('/members/me/listings')
    return mine.items.find((l) => l.id === listingId)?.reservationId ?? null
  }

  async function confirm() {
    setBusy(true)
    setError(null)
    try {
      const reservation = await findReservation()
      if (reservation === null) {
        setError(t('confirmSale.noReservation'))
        return
      }
      await api.post(`/listings/${listingId}/reservations/${reservation}/confirm`)
      setAsking(false)
      await onConfirmed()
    } catch (err) {
      setError(confirmSaleError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <Button
        size={size}
        onClick={() => {
          setError(null)
          setAsking(true)
        }}
      >
        {t('confirmSale.button')}
      </Button>
      {!asking && error && <Alert tone="error">{error}</Alert>}
      {asking && (
        <ConfirmDialog
          message={t('confirmSale.question', { title })}
          confirmText={t('confirmSale.yes')}
          cancelText={t('confirmSale.cancel')}
          busy={busy}
          error={error && <Alert tone="error">{error}</Alert>}
          onConfirm={() => void confirm()}
          onCancel={() => {
            setAsking(false)
            setError(null)
          }}
        />
      )}
    </>
  )
}
