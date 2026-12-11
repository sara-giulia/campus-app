import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { useAuth } from '../../app/auth/AuthContext'
import { setLoginNotice } from '../../app/auth/loginNotice'
import { Alert, Button, Card, TextField } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

function passwordErrorMessage(error: ApiError): {
  current?: string
  next?: string
  confirm?: string
  form?: string
} {
  switch (error.code) {
    case 'Auth.InvalidCredentials':
      return { current: translate('profile.error.currentWrong') }
    case 'Auth.WeakPassword':
      return { next: translate('profile.error.newWeak') }
    case 'Auth.PasswordsDoNotMatch':
      return { confirm: translate('auth.error.PasswordsDoNotMatch') }
    case 'Member.PasswordRequired':
      return { next: translate('profile.error.newRequired') }
    case 'Network.Unreachable':
      return { form: translate('common.networkUnreachable') }
    default:
      return { form: error.message }
  }
}

export function DangerZone() {
  const t = useT()
  const { logout } = useAuth()
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [confirmNewPassword, setConfirmNewPassword] = useState('')
  const [errors, setErrors] = useState<{ current?: string; next?: string; confirm?: string }>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setErrors({})
    setFormError(null)
    setSaving(true)
    try {
      await api.post<void>('/auth/change-password', {
        currentPassword,
        newPassword,
        confirmNewPassword,
      })
      // The API revoked every refresh token of the member, so log out now and let
      // RequireAuth send the user to /login, where the notice tells them why.
      setLoginNotice('passwordChanged')
      await logout()
    } catch (err) {
      if (err instanceof ApiError) {
        const placed = passwordErrorMessage(err)
        setErrors({ current: placed.current, next: placed.next, confirm: placed.confirm })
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
      <h2 className="profile__card-title">{t('profile.password.title')}</h2>
      <form onSubmit={submit} className="profile__form" noValidate>
        <TextField
          label={t('profile.password.current')}
          type="password"
          autoComplete="current-password"
          value={currentPassword}
          onChange={(e) => setCurrentPassword(e.target.value)}
          error={errors.current}
          required
        />
        <TextField
          label={t('profile.password.new')}
          type="password"
          autoComplete="new-password"
          value={newPassword}
          onChange={(e) => setNewPassword(e.target.value)}
          error={errors.next}
          hint={t('auth.passwordHint')}
          required
        />
        <TextField
          label={t('profile.password.confirm')}
          type="password"
          autoComplete="new-password"
          value={confirmNewPassword}
          onChange={(e) => setConfirmNewPassword(e.target.value)}
          error={errors.confirm}
          required
        />
        {formError && <Alert tone="error">{formError}</Alert>}
        <div className="profile__form-actions">
          <Button type="submit" loading={saving}>
            {saving ? t('profile.saving') : t('profile.password.submit')}
          </Button>
        </div>
      </form>
    </Card>
  )
}
