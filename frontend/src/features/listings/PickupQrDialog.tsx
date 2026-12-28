import { useCallback, useEffect, useRef, useState } from 'react'
import QRCode from 'qrcode'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Button, Loading } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { splitHms } from './pickupCountdown'

// POST /api/v1/listings/{id}/reservations/{reservationId}/pickup-token — seller-only endpoint that signs
// a short-lived HMAC token the buyer will scan.
interface PickupTokenResponse {
  token: string
  expiresAt: string
}

interface Props {
  listingId: string
  reservationId: string
  onClose: () => void
}

// The URL the QR encodes. We never ask the backend to reverse-know the frontend origin, so the dialog
// builds the deep link from `window.location.origin`. The scanned page lives at `/pickup/confirm?token=…`.
function buildScanUrl(token: string): string {
  return `${window.location.origin}/pickup/confirm?token=${encodeURIComponent(token)}`
}

// Dialog shown on the seller's listing page after they tap "Show pickup QR". Fetches a signed token,
// renders it as a QR on a <canvas>, and shows a countdown so the seller knows when to refresh. If the
// token runs out while the dialog is open, pressing "Refresh" issues a new one. The buyer scans the QR
// with their phone's camera, which takes them to /pickup/confirm, where they tap "Confirm pickup" and
// the backend marks the listing Sold (POST /api/v1/listings/pickup/confirm).
export function PickupQrDialog({ listingId, reservationId, onClose }: Props) {
  const t = useT()
  const [token, setToken] = useState<PickupTokenResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const [secondsLeft, setSecondsLeft] = useState<number | null>(null)
  const canvasRef = useRef<HTMLCanvasElement | null>(null)

  const fetchToken = useCallback(
    async (signal?: AbortSignal) => {
      setLoading(true)
      setError(null)
      try {
        const response = await api.get<PickupTokenResponse>(`/listings/${listingId}/reservations/${reservationId}/pickup-token`, { signal })
        setToken(response)
      } catch (err: unknown) {
        if (!isAbort(err)) setError(errorMessage(err))
      } finally {
        setLoading(false)
      }
    },
    [listingId, reservationId],
  )

  useEffect(() => {
    const controller = new AbortController()
    void fetchToken(controller.signal)
    return () => controller.abort()
  }, [fetchToken])

  useEffect(() => {
    if (!token) return undefined
    const expiresAt = new Date(token.expiresAt).getTime()
    const tick = () => {
      const remaining = Math.max(0, Math.round((expiresAt - Date.now()) / 1000))
      setSecondsLeft(remaining)
    }
    tick()
    const id = window.setInterval(tick, 1000)
    return () => window.clearInterval(id)
  }, [token])

  useEffect(() => {
    if (!token || !canvasRef.current) return
    const url = buildScanUrl(token.token)
    void QRCode.toCanvas(canvasRef.current, url, { width: 280, margin: 1 }).catch((err: unknown) => {
      setError(errorMessage(err))
    })
  }, [token])

  const expired = secondsLeft !== null && secondsLeft === 0
  const countdown = secondsLeft !== null && secondsLeft > 0 ? splitHms(secondsLeft) : null

  return (
    <div className="pickup-qr-overlay" role="dialog" aria-modal="true" aria-label={t('pickupQr.title')}>
      <div className="pickup-qr-dialog">
        <h2 className="pickup-qr-dialog__title">{t('pickupQr.title')}</h2>
        <p className="pickup-qr-dialog__lead">{t('pickupQr.lead')}</p>

        {loading && !token && <Loading text={t('pickupQr.loading')} />}
        {error && <Alert tone="error">{error}</Alert>}

        {token && (
          <>
            <canvas ref={canvasRef} className="pickup-qr-dialog__canvas" aria-label={t('pickupQr.canvasLabel')} />
            <p className="pickup-qr-dialog__countdown">{expired ? t('pickupQr.expired') : countdown ? t('pickupQr.expiresIn', countdown) : ''}</p>
          </>
        )}

        <div className="pickup-qr-dialog__actions">
          {(expired || error) && (
            <Button onClick={() => void fetchToken()} loading={loading}>
              {t('pickupQr.refresh')}
            </Button>
          )}
          <Button variant="secondary" onClick={onClose}>
            {t('pickupQr.close')}
          </Button>
        </div>
      </div>
    </div>
  )
}
