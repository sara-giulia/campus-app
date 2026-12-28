import { useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { api } from '../../api/client'
import { errorMessage } from '../../app/errorMessage'
import { Alert, Button, Card, PageHeader } from '../../app/ui'
import { useAuth } from '../../app/auth/AuthContext'
import { useT } from '../../i18n/LanguageContext'

// POST /api/v1/listings/pickup/confirm — buyer-only. The server verifies the HMAC token and that the
// authenticated caller is the reservation holder, then marks the listing Sold.
interface ConfirmResponse {
  listingId: string
  listingTitle: string
}

// The page the buyer lands on after scanning the seller's QR. It reads the token from the query string
// and asks the backend to confirm the pickup; a logged-out buyer sees the prompt to sign in, so their
// JWT is on the request and the server can check they are the reservation holder.
export function PickupConfirmPage() {
  const t = useT()
  const [params] = useSearchParams()
  const navigate = useNavigate()
  const { user } = useAuth()
  const token = params.get('token') ?? ''
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [confirmed, setConfirmed] = useState<ConfirmResponse | null>(null)

  if (!token) {
    return (
      <div className="pickup-confirm">
        <PageHeader eyebrow={t('pickupConfirm.eyebrow')} title={t('pickupConfirm.title')} />
        <Alert tone="error">{t('pickupConfirm.missingToken')}</Alert>
      </div>
    )
  }

  if (!user) {
    const returnTo = `/pickup/confirm?token=${encodeURIComponent(token)}`
    return (
      <div className="pickup-confirm">
        <PageHeader eyebrow={t('pickupConfirm.eyebrow')} title={t('pickupConfirm.title')} />
        <Card>
          <p>{t('pickupConfirm.signInHint')}</p>
          <Button onClick={() => void navigate(`/login?returnTo=${encodeURIComponent(returnTo)}`)}>{t('pickupConfirm.signIn')}</Button>
        </Card>
      </div>
    )
  }

  async function confirmPickup() {
    setBusy(true)
    setError(null)
    try {
      const response = await api.post<ConfirmResponse>('/listings/pickup/confirm', { token })
      setConfirmed(response)
    } catch (err: unknown) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  if (confirmed) {
    return (
      <div className="pickup-confirm">
        <PageHeader eyebrow={t('pickupConfirm.eyebrow')} title={t('pickupConfirm.doneTitle')} />
        <Card>
          <p>{t('pickupConfirm.doneBody', { title: confirmed.listingTitle })}</p>
          <Button onClick={() => void navigate('/listings')}>{t('pickupConfirm.backToListings')}</Button>
        </Card>
      </div>
    )
  }

  return (
    <div className="pickup-confirm">
      <PageHeader eyebrow={t('pickupConfirm.eyebrow')} title={t('pickupConfirm.title')} lead={t('pickupConfirm.lead')} />
      <Card>
        {error && <Alert tone="error">{error}</Alert>}
        <div className="pickup-confirm__buttons">
          <Button onClick={() => void confirmPickup()} loading={busy}>
            {busy ? t('pickupConfirm.confirming') : t('pickupConfirm.confirm')}
          </Button>
          <Button variant="secondary" onClick={() => void navigate('/listings')}>
            {t('pickupConfirm.cancel')}
          </Button>
        </div>
      </Card>
    </div>
  )
}
