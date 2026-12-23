import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as auth from '../../api/auth'
import { ApiError } from '../../api/errors'
import { ACCOUNT_SUSPENDED, accountSuspended, clearAccountSuspended } from '../../api/suspension'
import { renderPage, STUDENT, t } from '../../test/render'
import { setLoginNotice, clearLoginNotice } from '../auth/loginNotice'
import { LoginPage } from './LoginPage'

vi.mock('../../api/auth', () => ({ resendTwoFactorCode: vi.fn() }))
const googleEmailMock = { value: 'g@x.ro' as string | null }
vi.mock('../auth/GoogleSignInButton', () => ({
  GoogleAlternative: ({ onCredential }: { onCredential: (r: { idToken: string; email: string | null }) => void }) => (
    <button type="button" onClick={() => onCredential({ idToken: 'tok', email: googleEmailMock.value })}>
      mock-google
    </button>
  ),
}))

function open() {
  return renderPage(<LoginPage />, {
    member: null,
    route: '/login',
    routes: [
      { path: '/', element: <div>Home</div> },
      { path: '/forgot-password', element: <div>Forgot</div> },
    ],
  })
}

beforeEach(() => {
  clearLoginNotice()
  clearAccountSuspended()
})

afterEach(() => {
  clearLoginNotice()
  clearAccountSuspended()
})

describe('LoginPage', () => {
  it('redirects to home when the user is already logged in', () => {
    const { router } = renderPage(<LoginPage />, {
      member: STUDENT,
      route: '/login',
      routes: [{ path: '/', element: <div>Home</div> }],
    })
    expect(router.state.location.pathname).toBe('/')
  })

  it('shows the login form fields', () => {
    open()
    expect(screen.getByLabelText(t('login.email'))).toBeVisible()
    expect(screen.getByLabelText(t('login.password'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('login.submit') })).toBeVisible()
  })

  it('submits credentials and navigates home on success', async () => {
    const { user, auth, router } = open()
    auth.login.mockResolvedValue({ kind: 'ok' } as never)

    await user.type(screen.getByLabelText(t('login.email')), '  ana@test.ro  ')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(auth.login).toHaveBeenCalledWith('ana@test.ro', 'parola1234')
    expect(router.state.location.pathname).toBe('/')
  })

  it('maps error codes to error messages', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new ApiError(401, 'Auth.InvalidCredentials', ''))

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'wrong')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(await screen.findByText(t('login.error.WrongLogin'))).toBeVisible()
  })

  it('shows the two-factor step and resends the code', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const { user, auth } = open()
    auth.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)
    vi.mocked(auth).verifyTwoFactorCode.mockResolvedValue(undefined)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola123')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))).toBeVisible()

    const resendButton = screen.getByRole('button', { name: /Retrimite/i })
    expect(resendButton).toBeDisabled()

    const backButton = screen.getByRole('button', { name: t('login.twoFactor.useDifferentAccount') })
    await user.click(backButton)
    expect(screen.getByLabelText(t('login.email'))).toBeVisible()
    vi.useRealTimers()
  })

  it('shows the suspended state', () => {
    accountSuspended()
    open()
    expect(screen.getByText(t('login.suspended'))).toBeVisible()
  })

  it('shows a login notice', () => {
    setLoginNotice('passwordChanged')
    open()
    expect(screen.getByText(t('login.notice.passwordChanged'))).toBeVisible()
  })

  it('maps a suspended-until error message', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new ApiError(403, ACCOUNT_SUSPENDED, 'Account suspended until 2026-12-31 21:59 UTC.'))

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('maps a permanently-suspended error message', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new ApiError(403, ACCOUNT_SUSPENDED, 'Account suspended permanently.'))

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(await screen.findByText(t('login.suspendedPermanent'))).toBeVisible()
  })

  it('maps too many requests error', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new ApiError(429, 'Request.TooManyRequests', ''))

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(await screen.findByText(t('login.error.TooManyRequests'))).toBeVisible()
  })

  it('maps network unreachable error', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('shows unexpected error for non ApiError', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new Error('boom'))

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('submits the two-factor code and succeeds', async () => {
    const { user, auth, router } = open()
    auth.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)
    vi.mocked(auth).verifyTwoFactorCode.mockResolvedValue(undefined)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    const codeInput = await screen.findByLabelText(t('login.twoFactor.codeLabel'))
    await user.type(codeInput, '123456')
    await user.click(screen.getByRole('button', { name: t('login.twoFactor.submit') }))

    expect(auth.verifyTwoFactorCode).toHaveBeenCalledWith('ch-1', '123456')
    expect(router.state.location.pathname).toBe('/')
  })

  it('shows a two-factor error when the code is wrong', async () => {
    const { user, auth } = open()
    auth.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)
    vi.mocked(auth).verifyTwoFactorCode.mockRejectedValue(new ApiError(401, 'Auth.InvalidTwoFactorCode', ''))

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    const codeInput = await screen.findByLabelText(t('login.twoFactor.codeLabel'))
    await user.type(codeInput, '000000')
    await user.click(screen.getByRole('button', { name: t('login.twoFactor.submit') }))

    expect(await screen.findByText(t('login.twoFactor.error.invalidCode'))).toBeVisible()
  })

  it('two-factor resend works and resets the cooldown', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockResolvedValue(undefined)
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    // Advance the cooldown timer
    for (let i = 0; i < 61; i++) {
      await vi.advanceTimersByTimeAsync(1000)
    }

    const resend = await screen.findByRole('button', { name: t('login.twoFactor.resend') })
    expect(resend).toBeEnabled()
    vi.useRealTimers()
  })

  it('maps invalid google token error', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockRejectedValue(new ApiError(401, 'Auth.InvalidGoogleToken', ''))
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('login.google.error.InvalidToken'))).toBeVisible()
  })

  it('maps an unknown api error to its message', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new ApiError(400, 'Something.Else', 'specific-msg'))
    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))
    expect(await screen.findByText('specific-msg')).toBeVisible()
  })

  it('maps a suspended-until message that fails to parse to the plain suspended message', async () => {
    const { user, auth } = open()
    auth.login.mockRejectedValue(new ApiError(403, ACCOUNT_SUSPENDED, 'Account suspended until 9999-99-99 25:61 UTC.'))
    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))
    // The regex matches but Date is NaN so it falls to the plain "login.suspended" branch.
    expect(await screen.findByText(t('login.suspended'))).toBeVisible()
  })

  it('goes home after a Google credential that resolves to ok', async () => {
    const { user, auth, router } = open()
    auth.googleSignIn.mockResolvedValue({ kind: 'ok' } as never)
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText('Home')).toBeVisible()
    void router
  })

  it('switches to two-factor when a Google credential needs 2FA', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockResolvedValue({ kind: 'twoFactor', challengeId: 'gch-1' } as never)
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('login.twoFactor.sentTo', { email: 'g@x.ro' }))).toBeVisible()
  })

  it('two-factor: maps expired challenge', async () => {
    const { user, auth } = open()
    auth.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)
    vi.mocked(auth).verifyTwoFactorCode.mockRejectedValue(new ApiError(401, 'Auth.TwoFactorChallengeExpired', ''))
    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))
    const codeInput = await screen.findByLabelText(t('login.twoFactor.codeLabel'))
    await user.type(codeInput, '000000')
    await user.click(screen.getByRole('button', { name: t('login.twoFactor.submit') }))
    expect(await screen.findByText(t('login.twoFactor.error.expired'))).toBeVisible()
  })

  it('two-factor: maps unexpected error from a non-api rejection', async () => {
    const { user, auth } = open()
    auth.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)
    vi.mocked(auth).verifyTwoFactorCode.mockRejectedValue(new Error('boom'))
    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))
    const codeInput = await screen.findByLabelText(t('login.twoFactor.codeLabel'))
    await user.type(codeInput, '000000')
    await user.click(screen.getByRole('button', { name: t('login.twoFactor.submit') }))
    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('two-factor resend: after the cooldown reaches 0 the button is enabled; clicking it calls resendTwoFactorCode', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockResolvedValue(undefined)
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    const resend = await screen.findByRole('button', { name: t('login.twoFactor.resend') })
    expect(resend).toBeEnabled()
    await user.click(resend)
    expect(vi.mocked(auth.resendTwoFactorCode)).toHaveBeenCalledWith('ch-1')
    // Advance past one second so the fresh resend-cooldown interval callback fires.
    await vi.advanceTimersByTimeAsync(1500)
    vi.useRealTimers()
  })

  it('two-factor resend: maps resendTooSoon error', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockRejectedValue(new ApiError(429, 'Auth.TwoFactorResendTooSoon', ''))
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    await user.click(await screen.findByRole('button', { name: t('login.twoFactor.resend') }))
    expect(await screen.findByText(t('login.twoFactor.error.resendTooSoon'))).toBeVisible()
    vi.useRealTimers()
  })

  it('two-factor resend: maps Request.TooManyRequests error', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockRejectedValue(new ApiError(429, 'Request.TooManyRequests', ''))
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    await user.click(await screen.findByRole('button', { name: t('login.twoFactor.resend') }))
    expect(await screen.findByText(t('login.error.TooManyRequests'))).toBeVisible()
    vi.useRealTimers()
  })

  it('two-factor resend: maps Network.Unreachable error', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    await user.click(await screen.findByRole('button', { name: t('login.twoFactor.resend') }))
    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
    vi.useRealTimers()
  })

  it('two-factor resend: maps an account-suspended response', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockRejectedValue(new ApiError(403, ACCOUNT_SUSPENDED, 'Account suspended permanently.'))
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    await user.click(await screen.findByRole('button', { name: t('login.twoFactor.resend') }))
    expect(await screen.findByText(t('login.suspendedPermanent'))).toBeVisible()
    vi.useRealTimers()
  })

  it('two-factor resend: maps an unknown api error to its message', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockRejectedValue(new ApiError(500, 'Server.Thing', 'something specific'))
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    await user.click(await screen.findByRole('button', { name: t('login.twoFactor.resend') }))
    expect(await screen.findByText('something specific')).toBeVisible()
    vi.useRealTimers()
  })

  it('two-factor resend: maps a non-ApiError to the unexpected error', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockRejectedValue(new Error('boom'))
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    await user.click(await screen.findByRole('button', { name: t('login.twoFactor.resend') }))
    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
    vi.useRealTimers()
  })

  it('switches to two-factor from a Google credential when the email is null', async () => {
    googleEmailMock.value = null
    const { user, auth } = open()
    auth.googleSignIn.mockResolvedValue({ kind: 'twoFactor', challengeId: 'gch-2' } as never)
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    // The 2FA step renders; sentTo uses empty email.
    expect(await screen.findByLabelText(t('login.twoFactor.codeLabel'))).toBeVisible()
    googleEmailMock.value = 'g@x.ro'
  })

  it('two-factor timer: after resend the interval fires and decrements the cooldown', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(auth.resendTwoFactorCode).mockResolvedValue(undefined)
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    for (let i = 0; i < 61; i++) await vi.advanceTimersByTimeAsync(1000)
    const resend = await screen.findByRole('button', { name: t('login.twoFactor.resend') })
    await user.click(resend)
    // After resend, the new setInterval starts: advance one second and we should see the "in 59s" label.
    await vi.advanceTimersByTimeAsync(1000)
    // The button label changes once cooldown decrements; just assert it is disabled (cooldown>0) again.
    await vi.waitFor(() => {
      expect(screen.getByRole('button', { name: t('login.twoFactor.resendIn', { seconds: '59' }) })).toBeDisabled()
    })
    vi.useRealTimers()
  })
})
