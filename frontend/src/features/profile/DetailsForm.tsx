import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { Alert, Button, Card, TextField } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

function nameErrorMessage(error: ApiError): { field?: string; form?: string } {
  switch (error.code) {
    case 'Member.InvalidName':
      return { field: translate('profile.error.InvalidName') }
    case 'Network.Unreachable':
      return { form: translate('common.networkUnreachable') }
    default:
      return { form: error.message }
  }
}

export function DetailsForm({ name, onChange }: { name: string; onChange: (name: string) => void }) {
  const t = useT()
  const [value, setValue] = useState(name)
  const [fieldError, setFieldError] = useState<string | null>(null)
  const [formError, setFormError] = useState<string | null>(null)
  const [success, setSuccess] = useState(false)
  const [saving, setSaving] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFieldError(null)
    setFormError(null)
    setSuccess(false)
    setSaving(true)
    try {
      await api.put<void>('/members/me', { name: value.trim() })
      onChange(value.trim())
      setSuccess(true)
    } catch (err) {
      if (err instanceof ApiError) {
        const placed = nameErrorMessage(err)
        setFieldError(placed.field ?? null)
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
      <h2 className="profile__card-title">{t('profile.name.title')}</h2>
      <form onSubmit={submit} className="profile__form" noValidate>
        <TextField
          label={t('profile.name.label')}
          value={value}
          onChange={(e) => {
            setValue(e.target.value)
            setSuccess(false)
          }}
          error={fieldError}
          autoComplete="name"
          required
        />
        {formError && <Alert tone="error">{formError}</Alert>}
        {success && <Alert tone="success">{t('profile.name.updated')}</Alert>}
        <div className="profile__form-actions">
          <Button type="submit" loading={saving} disabled={value.trim() === name}>
            {saving ? t('profile.saving') : t('profile.name.submit')}
          </Button>
        </div>
      </form>
    </Card>
  )
}
