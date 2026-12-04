import { useEffect, useRef, useState } from 'react'
import { GOOGLE_CLIENT_ID } from '../../api/config'
import { getLanguage } from '../../i18n/store'
import { useT } from '../../i18n/LanguageContext'
import { Alert } from '../ui'
import './google-signin-button.css'
import {
  loadGoogleIdentity,
  readEmailFromIdToken,
  type GoogleButtonOptions,
  type GoogleIdApi,
} from './google'

// Mode drives the label Google shows ("Sign in with Google" vs. "Sign up with Google");
// the exchange with the API is the same either way, because /auth/google auto-creates a
// member on the first sign-in.
export type GoogleSignInButtonMode = 'signin' | 'signup'

export interface GoogleSignInResult {
  idToken: string
  email: string | null
}

interface GoogleSignInButtonProps {
  mode: GoogleSignInButtonMode
  disabled?: boolean
  onCredential: (result: GoogleSignInResult) => void
}

// Measured width Google uses to center the "G" icon and the label (its max is 400).
const BUTTON_WIDTH = 320

// Renders the official Google "Continue/Sign in with Google" button when a Client ID is
// configured. The button is rendered by Google's own script into a plain <div>, so the
// surrounding React does not own its DOM; we only wire the callback and the layout.
// A missing Client ID hides the button entirely, so the login form keeps working on
// builds where Google sign-in has not been set up yet.
export function GoogleSignInButton({ mode, disabled, onCredential }: GoogleSignInButtonProps) {
  const t = useT()
  const hostRef = useRef<HTMLDivElement | null>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    if (!GOOGLE_CLIENT_ID) return
    let cancelled = false
    let api: GoogleIdApi | null = null

    loadGoogleIdentity()
      .then((loaded) => {
        if (cancelled || !hostRef.current) return
        api = loaded
        // initialize or renderButton can throw synchronously (bad client id, origin not allowed
        // for this Client ID in Google Cloud Console, etc.); without this the host <div> stays
        // empty and nothing hints at why the button never appeared.
        try {
          api.initialize({
            client_id: GOOGLE_CLIENT_ID,
            callback: ({ credential }) =>
              onCredential({ idToken: credential, email: readEmailFromIdToken(credential) }),
            cancel_on_tap_outside: true,
          })
          api.renderButton(hostRef.current, buttonOptions(mode))
        } catch {
          setFailed(true)
        }
      })
      .catch(() => {
        if (!cancelled) setFailed(true)
      })

    return () => {
      cancelled = true
      // Stop any pending One Tap flow when the page unmounts so the next mount starts fresh.
      api?.cancel()
    }
  }, [mode, onCredential])

  if (!GOOGLE_CLIENT_ID) return null
  if (failed) return <Alert tone="error">{t('login.google.error.loadFailed')}</Alert>

  // Google's script writes into hostRef; disabled greys the host so the button cannot be
  // clicked while the form is already submitting.
  return (
    <div
      ref={hostRef}
      className="google-signin"
      data-disabled={disabled ? 'true' : undefined}
      aria-busy={disabled ? 'true' : undefined}
    />
  )
}

function buttonOptions(mode: GoogleSignInButtonMode): GoogleButtonOptions {
  return {
    theme: 'outline',
    size: 'large',
    text: mode === 'signup' ? 'signup_with' : 'signin_with',
    shape: 'pill',
    logo_alignment: 'left',
    width: BUTTON_WIDTH,
    locale: getLanguage(),
  }
}

// The button plus the "or" separator above it, so Login and Register can drop one element
// after their form. When GOOGLE_CLIENT_ID is empty the whole block renders nothing, which
// keeps the forms unchanged on builds that do not configure Google sign-in.
export function GoogleAlternative(props: GoogleSignInButtonProps) {
  const t = useT()
  if (!GOOGLE_CLIENT_ID) return null
  return (
    <div className="google-alternative">
      <div className="google-alternative__divider">
        <span>{t('login.google.or')}</span>
      </div>
      <GoogleSignInButton {...props} />
    </div>
  )
}
