import { translate } from '../../i18n/store'

export interface PasswordFieldErrors {
  password?: string
  confirmPassword?: string
}

// The password errors of the API, placed on their field (register and reset password).
// null: not a password error, the caller places it.
export function placePasswordError(code: string): PasswordFieldErrors | null {
  switch (code) {
    case 'Auth.WeakPassword':
      return { password: translate('auth.error.WeakPassword') }
    case 'Auth.PasswordsDoNotMatch':
      return { confirmPassword: translate('auth.error.PasswordsDoNotMatch') }
    case 'Member.PasswordRequired':
      return { password: translate('auth.error.PasswordRequired') }
    default:
      return null
  }
}
