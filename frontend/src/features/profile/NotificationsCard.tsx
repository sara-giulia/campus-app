import { useEffect, useState } from 'react'
import { errorMessage } from '../../app/errorMessage'
import { Alert, Button, Card, Loading } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { pushBackend } from '../../push/backend'
import { disablePush, enablePush, readPushState, type PushState } from '../../push/subscription'

const currentState = (): Promise<PushState> => readPushState(pushBackend).catch(() => 'unsupported')

// "Notificări" in the profile: turns Web Push on or off for this browser.
export function NotificationsCard() {
  const t = useT()
  const [state, setState] = useState<PushState | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    void currentState().then(setState)
  }, [])

  async function toggle() {
    setBusy(true)
    setError(null)
    try {
      setState(await (state === 'on' ? disablePush : enablePush)(pushBackend))
    } catch (err) {
      setError(errorMessage(err))
      // The browser may have changed before the error: read it again.
      setState(await currentState())
    } finally {
      setBusy(false)
    }
  }

  return (
    <Card className="profile__card">
      <h2 className="profile__card-title">{t('push.title')}</h2>
      <p className="profile__two-factor-hint">{t('push.hint')}</p>
      {error && <Alert tone="error">{error}</Alert>}
      {state === null && <Loading text={t('push.loading')} />}
      {(state === 'unsupported' || state === 'unavailable' || state === 'denied') && (
        <Alert tone="info">{t(`push.${state}`)}</Alert>
      )}
      {(state === 'on' || state === 'off') && (
        <>
          <p className="profile__two-factor-status">{t(`push.${state}`)}</p>
          <div className="profile__form-actions">
            <Button variant={state === 'on' ? 'secondary' : 'primary'} loading={busy} onClick={() => void toggle()}>
              {state === 'on' ? t('push.disable') : t('push.enable')}
            </Button>
          </div>
        </>
      )}
    </Card>
  )
}
