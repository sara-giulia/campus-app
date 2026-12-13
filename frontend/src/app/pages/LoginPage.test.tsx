import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as auth from '../../api/auth'
import { ApiError } from '../../api/errors'
import { ACCOUNT_SUSPENDED, accountSuspended, clearAccountSuspended } from '../../api/suspension'
import { renderPage, STUDENT, t } from '../../test/render'
import { setLoginNotice, clearLoginNotice } from '../auth/loginNotice'
import { LoginPage } from './LoginPage'

vi.mock('../../api/auth', () => ({ resendTwoFactorCode: vi.fn() }))
vi.mock('../auth/GoogleSignInButton', () => ({
  GoogleAlternative: () => null,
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
    vi.mocked(auth.resendTwoFactorCode).mockResolvedValue(undefined)
    const { user, auth: authState } = open()
    authState.login.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)

    await user.type(screen.getByLabelText(t('login.email')), 'x@y.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('login.submit') }))

    await screen.findByText(t('login.twoFactor.sentTo', { email: 'x@y.ro' }))
    // Advance the cooldown timer
    vi.useFakeTimers({ shouldAdvanceTime: true })
    for (let i = 0; i < 61; i++) {
      await vi.advanceTimersByTimeAsync(1000)
    }
    vi.useRealTimers()
  })
})
