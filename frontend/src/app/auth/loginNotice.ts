import type { TKey } from '../../i18n/ro'

// A message the login page shows once the user lands there after being logged out on purpose
// (for now only after a password change). Kept in sessionStorage so it survives the redirect
// and a page reload; LoginPage clears it after a successful login.
export type LoginNotice = 'passwordChanged'

export const loginNoticeText: Record<LoginNotice, TKey> = {
  passwordChanged: 'login.notice.passwordChanged',
}

const STORAGE_KEY = 'campusmarket.loginNotice'

function isLoginNotice(value: string | null): value is LoginNotice {
  return value !== null && value in loginNoticeText
}

export function setLoginNotice(notice: LoginNotice): void {
  try {
    sessionStorage.setItem(STORAGE_KEY, notice)
  } catch {
    // Storage blocked: the user is still logged out, just without the message.
  }
}

export function getLoginNotice(): LoginNotice | null {
  try {
    const value = sessionStorage.getItem(STORAGE_KEY)
    return isLoginNotice(value) ? value : null
  } catch {
    return null
  }
}

export function clearLoginNotice(): void {
  try {
    sessionStorage.removeItem(STORAGE_KEY)
  } catch {
    // Nothing to clear.
  }
}
