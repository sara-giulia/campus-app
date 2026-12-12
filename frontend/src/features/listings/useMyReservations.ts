import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { translate } from '../../i18n/store'
import { placeReservationError } from './errors'
import type { GetMyReservationsResponse, MyReservationItem } from './types'

// Buyer-side reservations: GET /members/me/reservations drives the list; cancel is DELETE on the
// listing's reservation. A row keeps its own error locally (rowError[id]) so cancelling another
// row never wipes an error you can still read. Review results flow in through markReviewed.
export function useMyReservations() {
  const [items, setItems] = useState<MyReservationItem[] | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [cancellingId, setCancellingId] = useState<string | null>(null)
  const [rowError, setRowError] = useState<Record<string, string | null>>({})

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetMyReservationsResponse>('/members/me/reservations', { signal: controller.signal })
      .then((data) => setItems(data.items))
      .catch((err: unknown) => {
        if (err instanceof DOMException && err.name === 'AbortError') return
        setLoadError(toLoadError(err))
      })
    return () => controller.abort()
  }, [])

  async function reload() {
    try {
      const data = await api.get<GetMyReservationsResponse>('/members/me/reservations')
      setItems(data.items)
    } catch (err) {
      setLoadError(toLoadError(err))
    }
  }

  // Runs after the buyer confirmed in the dialog; the row shows the progress and any error.
  async function cancel(reservation: MyReservationItem) {
    setCancellingId(reservation.reservationId)
    setRowError((prev) => ({ ...prev, [reservation.reservationId]: null }))
    try {
      await api.delete<void>(`/listings/${reservation.listingId}/reservations/${reservation.reservationId}`)
      await reload()
    } catch (err) {
      setRowError((prev) => ({
        ...prev,
        [reservation.reservationId]: err instanceof ApiError ? placeReservationError(err) : translate('common.unexpectedError'),
      }))
    } finally {
      setCancellingId(null)
    }
  }

  function markReviewed(reservationId: string) {
    setItems((prev) => prev?.map((r) => (r.reservationId === reservationId ? { ...r, reviewed: true } : r)) ?? null)
  }

  return { items, loadError, cancellingId, rowError, cancel, markReviewed }
}

function toLoadError(err: unknown): string {
  if (err instanceof ApiError) {
    return err.code === 'Network.Unreachable' ? translate('common.networkUnreachable') : err.message
  }
  return translate('common.unexpectedError')
}
