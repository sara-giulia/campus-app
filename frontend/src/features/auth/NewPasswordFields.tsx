import { TextField } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import type { PasswordFieldErrors } from './passwordErrors'

interface NewPasswordFieldsProps {
  passwordLabel: string
  password: string
  confirmPassword: string
  onPasswordChange: (value: string) => void
  onConfirmPasswordChange: (value: string) => void
  errors: PasswordFieldErrors
  autoFocus?: boolean
}

// "Parolă" (with the rules as hint) and "Confirmă parola", for a new password.
export function NewPasswordFields({
  passwordLabel,
  password,
  confirmPassword,
  onPasswordChange,
  onConfirmPasswordChange,
  errors,
  autoFocus = false,
}: NewPasswordFieldsProps) {
  const t = useT()
  return (
    <>
      <TextField
        label={passwordLabel}
        type="password"
        autoComplete="new-password"
        value={password}
        onChange={(e) => onPasswordChange(e.target.value)}
        error={errors.password}
        hint={t('auth.passwordHint')}
        required
        autoFocus={autoFocus}
      />
      <TextField
        label={t('auth.confirmPassword')}
        type="password"
        autoComplete="new-password"
        value={confirmPassword}
        onChange={(e) => onConfirmPasswordChange(e.target.value)}
        error={errors.confirmPassword}
        required
      />
    </>
  )
}
