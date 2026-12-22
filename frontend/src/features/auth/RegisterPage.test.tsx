import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { register } from '../../api/auth'
import { ApiError } from '../../api/errors'
import { renderPage, STUDENT, t } from '../../test/render'
import { RegisterPage } from './RegisterPage'

vi.mock('../../api/auth', () => ({ register: vi.fn() }))
vi.mock('../../app/auth/GoogleSignInButton', () => ({
  GoogleAlternative: ({ onCredential }: { onCredential: (r: { idToken: string; email: string | null }) => void }) => (
    <button type="button" onClick={() => onCredential({ idToken: 'tok', email: 'g@x.ro' })}>
      mock-google
    </button>
  ),
}))

function open() {
  return renderPage(<RegisterPage />, {
    route: '/register',
    routes: [
      { path: '/', element: <p>home</p> },
      { path: '/login', element: <p>login</p> },
    ],
  })
}

function fill(user: ReturnType<typeof renderPage>['user']) {
  return async () => {
    await user.type(screen.getByLabelText(t('auth.register.name')), 'Ana')
    await user.type(screen.getByLabelText(t('login.email')), 'ana@test.ro')
    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'parola1234')
  }
}

describe('RegisterPage', () => {
  it('given a signed-in member when the page opens then redirects to the home page', () => {
    const { router } = renderPage(<RegisterPage />, {
      route: '/register',
      member: STUDENT,
      routes: [{ path: '/', element: <p>home</p> }],
    })

    expect(router.state.location.pathname).toBe('/')
  })

  it('when the page opens then shows the register form fields and the submit button', () => {
    open()

    expect(screen.getByLabelText(t('auth.register.name'))).toBeVisible()
    expect(screen.getByLabelText(t('login.email'))).toBeVisible()
    expect(screen.getByLabelText(t('login.password'))).toBeVisible()
    expect(screen.getByLabelText(t('auth.confirmPassword'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('auth.register.submit') })).toBeVisible()
  })

  it('given a valid form when submitted then calls register and shows the created screen', async () => {
    vi.mocked(register).mockResolvedValue({
      id: 'm-1',
      name: 'Ana',
      email: 'ana@test.ro',
      role: 'Student',
      createdAt: '2026-01-01T00:00:00Z',
    })
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByRole('heading', { name: t('auth.register.createdTitle') })).toBeVisible()
    expect(screen.getByText('ana@test.ro')).toBeVisible()
    expect(register).toHaveBeenCalledWith({ name: 'Ana', email: 'ana@test.ro', password: 'parola1234', confirmPassword: 'parola1234' })
  })

  it('given an email taken error when submitted then shows the email taken message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(409, 'Member.EmailTaken', ''))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('auth.error.EmailTaken'))).toBeVisible()
  })

  it('given an invalid email error when submitted then shows the email invalid message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(400, 'Email.Invalid', ''))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('auth.error.EmailInvalid'))).toBeVisible()
  })

  it('given an empty email error when submitted then shows the email invalid message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(400, 'Email.Empty', ''))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('auth.error.EmailInvalid'))).toBeVisible()
  })

  it('given an invalid name error when submitted then shows the invalid name message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(400, 'Member.InvalidName', ''))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('auth.error.InvalidName'))).toBeVisible()
  })

  it('given a weak password when submitted then shows the weak password message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(400, 'Auth.WeakPassword', ''))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('auth.error.WeakPassword'))).toBeVisible()
  })

  it('given a network error when submitted then shows the network message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given too many requests when submitted then shows the too many requests message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(429, 'Request.TooManyRequests', ''))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('login.error.TooManyRequests'))).toBeVisible()
  })

  it('given an unknown api error when submitted then shows its message', async () => {
    vi.mocked(register).mockRejectedValue(new ApiError(500, 'Server.Oops', 'ceva nu a mers'))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText('ceva nu a mers')).toBeVisible()
  })

  it('given a non-api error when submitted then shows the unexpected error message', async () => {
    vi.mocked(register).mockRejectedValue(new Error('boom'))
    const { user } = open()

    await fill(user)()
    await user.click(screen.getByRole('button', { name: t('auth.register.submit') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given a Google credential that returns ok when clicked then navigates home', async () => {
    const { user, auth, router } = open()
    auth.googleSignIn.mockResolvedValue({ kind: 'ok' } as never)
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText('home')).toBeVisible()
    void router
  })

  it('given a Google credential that needs 2FA when clicked then shows the twoFactorNotice', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockResolvedValue({ kind: 'twoFactor', challengeId: 'ch-1' } as never)
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('auth.register.google.twoFactorNotice'))).toBeVisible()
  })

  it('given a Google invalid token error when clicked then shows the invalid token message', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockRejectedValue(new ApiError(401, 'Auth.InvalidGoogleToken', ''))
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('login.google.error.InvalidToken'))).toBeVisible()
  })

  it('given a Google account suspended error when clicked then shows the suspended message', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockRejectedValue(new ApiError(403, 'Member.AccountSuspended', 'suspended'))
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('login.suspended'))).toBeVisible()
  })

  it('given a Google too many requests error when clicked then shows the too many requests message', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockRejectedValue(new ApiError(429, 'Request.TooManyRequests', ''))
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('login.error.TooManyRequests'))).toBeVisible()
  })

  it('given a Google network error when clicked then shows the network message', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given a Google unknown api error when clicked then shows its message', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockRejectedValue(new ApiError(500, 'Server.Oops', 'something weird'))
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText('something weird')).toBeVisible()
  })

  it('given a Google non-api error when clicked then shows the unexpected error', async () => {
    const { user, auth } = open()
    auth.googleSignIn.mockRejectedValue(new Error('boom'))
    await user.click(screen.getByRole('button', { name: 'mock-google' }))
    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
