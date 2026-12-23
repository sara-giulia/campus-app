import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { forgotPassword } from '../../api/auth'
import { ApiError } from '../../api/errors'
import { renderPage, STUDENT, t } from '../../test/render'
import { ForgotPasswordPage } from './ForgotPasswordPage'

vi.mock('../../api/auth', () => ({ forgotPassword: vi.fn() }))

function open() {
  return renderPage(<ForgotPasswordPage />, {
    route: '/forgot-password',
    routes: [
      { path: '/', element: <p>home</p> },
      { path: '/login', element: <p>login</p> },
    ],
  })
}

describe('ForgotPasswordPage', () => {
  it('given a signed-in member when the page opens then redirects to the home page', () => {
    const { router } = renderPage(<ForgotPasswordPage />, {
      route: '/forgot-password',
      member: STUDENT,
      routes: [{ path: '/', element: <p>home</p> }],
    })

    expect(router.state.location.pathname).toBe('/')
  })

  it('when the page opens then shows the title the email field and the submit button', () => {
    open()

    expect(screen.getByRole('heading', { name: t('auth.forgot.title') })).toBeVisible()
    expect(screen.getByLabelText(t('login.email'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('auth.forgot.submit') })).toBeVisible()
  })

  it('given a valid email when submitted then calls the api and shows the sent alert', async () => {
    vi.mocked(forgotPassword).mockResolvedValue({ message: 'ok' })
    const { user } = open()

    await user.type(screen.getByLabelText(t('login.email')), '  ana@test.ro  ')
    await user.click(screen.getByRole('button', { name: t('auth.forgot.submit') }))

    expect(await screen.findByText(t('auth.forgot.sent'))).toBeVisible()
    expect(forgotPassword).toHaveBeenCalledWith('ana@test.ro')
  })

  it('given an invalid email error when submitted then shows the email invalid message on the field', async () => {
    vi.mocked(forgotPassword).mockRejectedValue(new ApiError(400, 'Email.Invalid', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('login.email')), 'bad')
    await user.click(screen.getByRole('button', { name: t('auth.forgot.submit') }))

    expect(await screen.findByText(t('auth.error.EmailInvalid'))).toBeVisible()
  })

  it('given an empty email error when submitted then shows the email invalid message on the field', async () => {
    vi.mocked(forgotPassword).mockRejectedValue(new ApiError(400, 'Email.Empty', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('login.email')), 'x')
    await user.click(screen.getByRole('button', { name: t('auth.forgot.submit') }))

    expect(await screen.findByText(t('auth.error.EmailInvalid'))).toBeVisible()
  })

  it('given a network error when submitted then shows the network message as a form alert', async () => {
    vi.mocked(forgotPassword).mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('login.email')), 'ana@test.ro')
    await user.click(screen.getByRole('button', { name: t('auth.forgot.submit') }))

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given too many requests when submitted then shows the too many requests message', async () => {
    vi.mocked(forgotPassword).mockRejectedValue(new ApiError(429, 'Request.TooManyRequests', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('login.email')), 'ana@test.ro')
    await user.click(screen.getByRole('button', { name: t('auth.forgot.submit') }))

    expect(await screen.findByText(t('login.error.TooManyRequests'))).toBeVisible()
  })

  it('given an unknown api error when submitted then shows its message', async () => {
    vi.mocked(forgotPassword).mockRejectedValue(new ApiError(500, 'Server.Oops', 'ceva nu a mers'))
    const { user } = open()

    await user.type(screen.getByLabelText(t('login.email')), 'ana@test.ro')
    await user.click(screen.getByRole('button', { name: t('auth.forgot.submit') }))

    expect(await screen.findByText('ceva nu a mers')).toBeVisible()
  })

  it('given a non-api error when submitted then shows the unexpected error message', async () => {
    vi.mocked(forgotPassword).mockRejectedValue(new Error('boom'))
    const { user } = open()

    await user.type(screen.getByLabelText(t('login.email')), 'ana@test.ro')
    await user.click(screen.getByRole('button', { name: t('auth.forgot.submit') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
