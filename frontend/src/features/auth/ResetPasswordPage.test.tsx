import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { resetPassword } from '../../api/auth'
import { ApiError } from '../../api/errors'
import { renderPage, STUDENT, t } from '../../test/render'
import { ResetPasswordPage } from './ResetPasswordPage'

vi.mock('../../api/auth', () => ({ resetPassword: vi.fn() }))

function open(route = '/reset-password?token=abc') {
  return renderPage(<ResetPasswordPage />, {
    route,
    path: '/reset-password',
    routes: [
      { path: '/', element: <p>home</p> },
      { path: '/login', element: <p>login</p> },
      { path: '/forgot-password', element: <p>forgot</p> },
    ],
  })
}

describe('ResetPasswordPage', () => {
  it('given a signed-in member when the page opens then redirects to the home page', () => {
    const { router } = renderPage(<ResetPasswordPage />, {
      route: '/reset-password?token=abc',
      path: '/reset-password',
      member: STUDENT,
      routes: [{ path: '/', element: <p>home</p> }],
    })

    expect(router.state.location.pathname).toBe('/')
  })

  it('given no token in the url when the page opens then shows the incomplete link alert and a link to ask a new one', () => {
    open('/reset-password')

    expect(screen.getByRole('heading', { name: t('auth.reset.incompleteTitle') })).toBeVisible()
    expect(screen.getByText(t('auth.reset.incompleteAlert'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('auth.reset.askNew') })).toHaveAttribute('href', '/forgot-password')
  })

  it('given a token when the page opens then shows the new password form', () => {
    open()

    expect(screen.getByRole('heading', { name: t('auth.reset.title') })).toBeVisible()
    expect(screen.getByLabelText(t('auth.reset.newPassword'))).toBeVisible()
    expect(screen.getByLabelText(t('auth.confirmPassword'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('auth.reset.submit') })).toBeVisible()
  })

  it('given a valid new password when submitted then calls the api and shows the done screen', async () => {
    vi.mocked(resetPassword).mockResolvedValue(undefined)
    const { user } = open()

    await user.type(screen.getByLabelText(t('auth.reset.newPassword')), 'parola1234')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('auth.reset.submit') }))

    expect(await screen.findByText(t('auth.reset.doneAlert'))).toBeVisible()
    expect(resetPassword).toHaveBeenCalledWith({ token: 'abc', newPassword: 'parola1234', confirmNewPassword: 'parola1234' })
  })

  it('given a weak password error when submitted then shows the weak password message on the password field', async () => {
    vi.mocked(resetPassword).mockRejectedValue(new ApiError(400, 'Auth.WeakPassword', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('auth.reset.newPassword')), 'short')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'short')
    await user.click(screen.getByRole('button', { name: t('auth.reset.submit') }))

    expect(await screen.findByText(t('auth.error.WeakPassword'))).toBeVisible()
  })

  it('given an invalid reset token error when submitted then shows the expired link screen', async () => {
    vi.mocked(resetPassword).mockRejectedValue(new ApiError(400, 'Auth.InvalidResetToken', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('auth.reset.newPassword')), 'parola1234')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('auth.reset.submit') }))

    expect(await screen.findByText(t('auth.reset.expiredAlert'))).toBeVisible()
  })

  it('given a network error when submitted then shows the network message', async () => {
    vi.mocked(resetPassword).mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('auth.reset.newPassword')), 'parola1234')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('auth.reset.submit') }))

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given too many requests when submitted then shows the too many requests message', async () => {
    vi.mocked(resetPassword).mockRejectedValue(new ApiError(429, 'Request.TooManyRequests', ''))
    const { user } = open()

    await user.type(screen.getByLabelText(t('auth.reset.newPassword')), 'parola1234')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('auth.reset.submit') }))

    expect(await screen.findByText(t('login.error.TooManyRequests'))).toBeVisible()
  })

  it('given an unknown api error when submitted then shows its message', async () => {
    vi.mocked(resetPassword).mockRejectedValue(new ApiError(500, 'Server.Oops', 'ceva nu a mers'))
    const { user } = open()

    await user.type(screen.getByLabelText(t('auth.reset.newPassword')), 'parola1234')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('auth.reset.submit') }))

    expect(await screen.findByText('ceva nu a mers')).toBeVisible()
  })

  it('given a non-api error when submitted then shows the unexpected error message', async () => {
    vi.mocked(resetPassword).mockRejectedValue(new Error('boom'))
    const { user } = open()

    await user.type(screen.getByLabelText(t('auth.reset.newPassword')), 'parola1234')
    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'parola1234')
    await user.click(screen.getByRole('button', { name: t('auth.reset.submit') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
