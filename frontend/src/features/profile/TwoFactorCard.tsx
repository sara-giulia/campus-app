import { useState } from 'react'
import { updateTwoFactor } from '../../api/auth'
import { ApiError } from '../../api/errors'
import { Alert, Button, Card, TextField } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

function twoFactorErrorMessage(error: ApiError): { current?: string; form?: string } {
  switch (error.code) {
    case 'Auth.InvalidCredentials':
      return { current: translate('profile.error.currentWrong') }
    case 'Network.Unreachable':
      return { form: translate('common.networkUnreachable') }
    default:
      return { form: error.message }
  }
}

export function TwoFactorCard({
  role,
  enabled,
  required,
  onToggled,
}: {
  role: 'Student' | 'Admin'
  enabled: boolean
  required: boolean
  onToggled: (enabled: boolean, required: boolean) => void
}) {
  const t = useT()
  const [password, setPassword] = useState('')
  const [currentError, setCurrentError] = useState<string | null>(null)
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const [success, setSuccess] = useState(false)

  async function toggle() {
    // The Admin role is 2FA-required regardless of the stored flag: the toggle is read-only there,
    // so this handler never fires. The guard is defensive in case someone manages to click it.
    if (required && role === 'Admin') return
    setCurrentError(null)
    setFormError(null)
    setSuccess(false)
    setSaving(true)
    const next = !enabled
    try {
      await updateTwoFactor({ enabled: next, currentPassword: password })
      onToggled(next, role === 'Admin' || next)
      setPassword('')
      setSuccess(true)
    } catch (err) {
      if (err instanceof ApiError) {
        const placed = twoFactorErrorMessage(err)
        setCurrentError(placed.current ?? null)
        setFormError(placed.form ?? null)
      } else {
        setFormError(translate('common.unexpectedError'))
      }
    } finally {
      setSaving(false)
    }
  }

  return (
    <Card className="profile__card">
      <h2 className="profile__card-title">{t('profile.twoFactor.title')}</h2>
      <p className="profile__two-factor-hint">{t('profile.twoFactor.hint')}</p>
      {role === 'Admin' ? (
        <Alert tone="info">{t('profile.twoFactor.adminAlwaysOn')}</Alert>
      ) : (
        <form
          onSubmit={(event) => {
            event.preventDefault()
            void toggle()
          }}
          className="profile__form"
          noValidate
        >
          <p className="profile__two-factor-status">
            {enabled ? t('profile.twoFactor.on') : t('profile.twoFactor.off')}
          </p>
          <TextField
            label={t('profile.password.current')}
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            error={currentError}
            required
          />
          {formError && <Alert tone="error">{formError}</Alert>}
          {success && (
            <Alert tone="success">
              {enabled ? t('profile.twoFactor.enabled') : t('profile.twoFactor.disabled')}
            </Alert>
          )}
          <div className="profile__form-actions">
            <Button type="submit" loading={saving} disabled={password.length === 0}>
              {saving
                ? t('profile.saving')
                : enabled
                ? t('profile.twoFactor.disable')
                : t('profile.twoFactor.enable')}
            </Button>
          </div>
        </form>
      )}
    </Card>
  )
}
