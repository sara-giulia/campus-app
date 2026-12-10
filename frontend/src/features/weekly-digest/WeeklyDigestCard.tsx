import { useState } from 'react'
import { api } from '../../api/client'
import { errorMessage } from '../../app/errorMessage'
import { Alert, Button, Card } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'

interface Props {
  enabled: boolean
  onChange: (enabled: boolean) => void
}

// "Rezumat săptămânal pe email" in the profile: turns the weekly digest email on or off
// (PUT /members/me/weekly-digest). The value comes from GET /members/me.
export function WeeklyDigestCard({ enabled, onChange }: Props) {
  const t = useT()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function toggle() {
    setBusy(true)
    setError(null)
    try {
      await api.put<void>('/members/me/weekly-digest', { enabled: !enabled })
      onChange(!enabled)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Card className="profile__card">
      <h2 className="profile__card-title">{t('weeklyDigest.title')}</h2>
      <p className="profile__two-factor-hint">{t('weeklyDigest.hint')}</p>
      {error && <Alert tone="error">{error}</Alert>}
      <p className="profile__two-factor-status">{t(enabled ? 'weeklyDigest.on' : 'weeklyDigest.off')}</p>
      <div className="profile__form-actions">
        <Button variant={enabled ? 'secondary' : 'primary'} loading={busy} onClick={() => void toggle()}>
          {enabled ? t('weeklyDigest.disable') : t('weeklyDigest.enable')}
        </Button>
      </div>
    </Card>
  )
}
