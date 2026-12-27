import { useCallback, useEffect, useRef, useState, useSyncExternalStore, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import { resendTwoFactorCode } from '../../api/auth'
import { ApiError } from '../../api/errors'
import { ACCOUNT_SUSPENDED, clearAccountSuspended, isAccountSuspended, onAccountSuspendedChange } from '../../api/suspension'
import { formatDate } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'
import { useAuth } from '../auth/AuthContext'
import { GoogleAlternative, type GoogleSignInResult } from '../auth/GoogleSignInButton'
import { clearLoginNotice, getLoginNotice, loginNoticeText } from '../auth/loginNotice'
import { Alert, Button, TextField } from '../ui'
import '../../features/auth/auth-picture.css'
import './login.css'

// Messages for the error codes POST /auth/login and POST /auth/google can return.
// Google adds Auth.InvalidGoogleToken; the two endpoints share the suspended / throttle /
// network branches, which is why the mapping is one function.
function loginErrorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) return translate('common.unexpectedError')
  switch (error.code) {
    case 'Auth.InvalidCredentials':
      return translate('login.error.WrongLogin')
    case 'Auth.InvalidGoogleToken':
      return translate('login.google.error.InvalidToken')
    case ACCOUNT_SUSPENDED:
      return suspendedMessage(error.message)
    case 'Request.TooManyRequests':
      return translate('login.error.TooManyRequests')
    case 'Network.Unreachable':
      return translate('common.networkUnreachable')
    default:
      return error.message
  }
}

// Messages for the error codes POST /auth/login/verify-code and /resend-code can return.
function twoFactorErrorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) return translate('common.unexpectedError')
  switch (error.code) {
    case 'Auth.InvalidTwoFactorCode':
      return translate('login.twoFactor.error.invalidCode')
    case 'Auth.TwoFactorChallengeExpired':
      return translate('login.twoFactor.error.expired')
    case 'Auth.TwoFactorResendTooSoon':
      return translate('login.twoFactor.error.resendTooSoon')
    case ACCOUNT_SUSPENDED:
      return suspendedMessage(error.message)
    case 'Request.TooManyRequests':
      return translate('login.error.TooManyRequests')
    case 'Network.Unreachable':
      return translate('common.networkUnreachable')
    default:
      return error.message
  }
}

// The 403 of login says "...suspended until 2026-12-31 21:59 UTC." or "...suspended permanently.";
// the date is shown in the user's time and language. The reason is only in the email the member got.
function suspendedMessage(apiMessage: string): string {
  const until = /until (\d{4}-\d{2}-\d{2}) (\d{2}:\d{2}) UTC/.exec(apiMessage)
  if (until) {
    const date = new Date(`${until[1]}T${until[2]}:00Z`)
    if (!Number.isNaN(date.getTime()))
      return translate('login.suspendedUntil', {
        date: formatDate(date, { day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit' }),
      })
  }
  if (/permanently/.test(apiMessage)) return translate('login.suspendedPermanent')
  return translate('login.suspended')
}

// Keeps only the digits of what the user typed, capped at six (the API expects exactly six).
function sanitizeCode(input: string): string {
  return input.replace(/\D/g, '').slice(0, 6)
}

// Server throttle on /auth/login/resend-code is 60 seconds between codes; the button is disabled
// for that long after each successful send so the user cannot waste a click.
const RESEND_COUNTDOWN_SECONDS = 60

interface TwoFactorState {
  challengeId: string
  email: string
}

export function LoginPage() {
  const { user, login, googleSignIn, verifyTwoFactorCode } = useAuth()
  const t = useT()
  const navigate = useNavigate()
  const location = useLocation()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  // Why the user was sent here (e.g. after a password change); gone after a successful login.
  const [notice] = useState(getLoginNotice)

  // RequireAuth sends the page the user wanted to open; go back there after login.
  // But when the user was logged out on purpose (any LoginNotice), that "from" is the page
  // they were on when they triggered it (e.g. /profile for a password change) — not a page
  // they were trying to reach. In that case go home instead of bouncing them back.
  const from = notice ? '/' : ((location.state as { from?: string } | null)?.from ?? '/')
  // Set when the client logged the user out because the account was suspended (see api/suspension.ts).
  const suspended = useSyncExternalStore(onAccountSuspendedChange, isAccountSuspended)

  // When step one of login tells us 2FA is required, we switch to the code form instead of navigating.
  const [twoFactor, setTwoFactor] = useState<TwoFactorState | null>(null)

  const goHomeAfterLogin = useCallback(() => {
    clearLoginNotice()
    clearAccountSuspended()
    navigate(from, { replace: true })
  }, [navigate, from])

  // Google Identity Services fires the callback outside React's event system; the
  // useCallback keeps the handler stable so the button is not re-rendered on every
  // keystroke in the email/password fields.
  const handleGoogleCredential = useCallback(
    async ({ idToken, email: googleEmail }: GoogleSignInResult) => {
      setError(null)
      setSubmitting(true)
      try {
        const result = await googleSignIn(idToken)
        if (result.kind === 'twoFactor') {
          setTwoFactor({ challengeId: result.challengeId, email: googleEmail ?? '' })
          return
        }
        goHomeAfterLogin()
      } catch (err) {
        setError(loginErrorMessage(err))
      } finally {
        setSubmitting(false)
      }
    },
    [googleSignIn, goHomeAfterLogin],
  )

  if (user) return <Navigate to={from} replace />

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)
    setSubmitting(true)
    try {
      const result = await login(email.trim(), password)
      if (result.kind === 'twoFactor') {
        setTwoFactor({ challengeId: result.challengeId, email: email.trim() })
        setPassword('')
        return
      }
      goHomeAfterLogin()
    } catch (err) {
      setError(loginErrorMessage(err))
    } finally {
      setSubmitting(false)
    }
  }

  function handleBackFromTwoFactor() {
    setTwoFactor(null)
    setError(null)
  }

  return (
    <div className="login">
      <div className="login__form-side">
        <h1 className="login__title">{t('login.title')}</h1>
        <p className="login__subtitle">{t('login.subtitle')}</p>
        {suspended && !error && <Alert tone="error">{t('login.suspended')}</Alert>}

        {twoFactor ? (
          <TwoFactorStep
            challengeId={twoFactor.challengeId}
            email={twoFactor.email}
            onBack={handleBackFromTwoFactor}
            onSuccess={goHomeAfterLogin}
            verify={verifyTwoFactorCode}
          />
        ) : (
          <>
            <form onSubmit={handleSubmit} className="login__form">
              {notice && <Alert tone="info">{t(loginNoticeText[notice])}</Alert>}
              <TextField
                label={t('login.email')}
                type="email"
                autoComplete="email"
                placeholder={t('login.emailPlaceholder')}
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
                autoFocus
              />
              <TextField
                label={t('login.password')}
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
              />
              <p className="login__forgot">
                <Link to="/forgot-password">{t('login.forgot')}</Link>
              </p>
              {error && <Alert tone="error">{error}</Alert>}
              <Button type="submit" size="lg" block loading={submitting}>
                {submitting ? t('login.checking') : t('login.submit')}
              </Button>
            </form>
            <GoogleAlternative mode="signin" disabled={submitting} onCredential={handleGoogleCredential} />
          </>
        )}
      </div>

      <div className="login__picture" aria-hidden="true" />
    </div>
  )
}

interface TwoFactorStepProps {
  challengeId: string
  email: string
  onBack: () => void
  onSuccess: () => void
  verify: (challengeId: string, code: string) => Promise<void>
}

function TwoFactorStep({ challengeId, email, onBack, onSuccess, verify }: TwoFactorStepProps) {
  const t = useT()
  const [code, setCode] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [verifying, setVerifying] = useState(false)
  const [resending, setResending] = useState(false)
  const [info, setInfo] = useState<string | null>(null)
  const [cooldown, setCooldown] = useState(RESEND_COUNTDOWN_SECONDS)
  // Keep the active timer so we can clear it on every state change (new send, unmount, etc.).
  const timerRef = useRef<ReturnType<typeof setInterval> | null>(null)

  useEffect(() => {
    // The ref starts as null and this effect only runs on mount, so no stale timer to clear here.
    timerRef.current = setInterval(() => {
      setCooldown((previous) => (previous <= 1 ? 0 : previous - 1))
    }, 1000)
    return () => {
      if (timerRef.current) clearInterval(timerRef.current)
    }
  }, [])

  useEffect(() => {
    if (cooldown === 0 && timerRef.current) {
      clearInterval(timerRef.current)
      timerRef.current = null
    }
  }, [cooldown])

  async function handleVerify(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)
    setInfo(null)
    setVerifying(true)
    try {
      await verify(challengeId, code)
      onSuccess()
    } catch (err) {
      setError(twoFactorErrorMessage(err))
    } finally {
      setVerifying(false)
    }
  }

  async function handleResend() {
    // The button is disabled during the cooldown and while a resend is already in flight, so the UI
    // never calls this twice; this guard is just insurance against the keyboard-fired click.
    /* v8 ignore next */
    if (cooldown > 0) return
    setError(null)
    setInfo(null)
    setResending(true)
    try {
      await resendTwoFactorCode(challengeId)
      setInfo(t('login.twoFactor.resent'))
      setCooldown(RESEND_COUNTDOWN_SECONDS)
      // handleResend only runs with cooldown === 0, which means the "cooldown reached 0" effect has
      // already cleared the previous interval (timerRef.current === null). Start a fresh one.
      timerRef.current = setInterval(() => {
        /* c8 ignore next */
        setCooldown((previous) => (previous <= 1 ? 0 : previous - 1))
      }, 1000)
    } catch (err) {
      setError(twoFactorErrorMessage(err))
    } finally {
      setResending(false)
    }
  }

  const resendLabel = cooldown > 0 ? t('login.twoFactor.resendIn', { seconds: String(cooldown) }) : t('login.twoFactor.resend')

  return (
    <form onSubmit={handleVerify} className="login__form" noValidate>
      <p className="login__subtitle">{t('login.twoFactor.sentTo', { email })}</p>
      <TextField
        label={t('login.twoFactor.codeLabel')}
        inputMode="numeric"
        autoComplete="one-time-code"
        pattern="\d{6}"
        placeholder="123456"
        value={code}
        onChange={(e) => setCode(sanitizeCode(e.target.value))}
        required
        autoFocus
      />
      {info && <Alert tone="info">{info}</Alert>}
      {error && <Alert tone="error">{error}</Alert>}
      <Button type="submit" size="lg" block loading={verifying} disabled={code.length !== 6}>
        {verifying ? t('login.twoFactor.verifying') : t('login.twoFactor.submit')}
      </Button>
      <div className="login__two-factor-actions">
        <Button type="button" variant="ghost" onClick={handleResend} disabled={cooldown > 0 || resending}>
          {resendLabel}
        </Button>
        <Button type="button" variant="ghost" onClick={onBack}>
          {t('login.twoFactor.useDifferentAccount')}
        </Button>
      </div>
    </form>
  )
}
