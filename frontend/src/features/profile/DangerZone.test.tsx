import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { renderPage, STUDENT, t } from '../../test/render'
import { DangerZone } from './DangerZone'
import { getLoginNotice } from '../../app/auth/loginNotice'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function open() {
  return renderPage(<DangerZone />, { member: STUDENT })
}

async function fillAndSubmit(
  user: ReturnType<typeof renderPage>['user'],
  values: { current?: string; next?: string; confirm?: string } = {},
) {
  await user.type(screen.getByLabelText(t('profile.password.current')), values.current ?? 'old-pass')
  await user.type(screen.getByLabelText(t('profile.password.new')), values.next ?? 'new-pass')
  await user.type(screen.getByLabelText(t('profile.password.confirm')), values.confirm ?? 'new-pass')
  await user.click(screen.getByRole('button', { name: t('profile.password.submit') }))
}

describe('DangerZone', () => {
  it('given valid inputs when the submit succeeds then stores the login notice and logs out', async () => {
    vi.mocked(api.post).mockResolvedValue(undefined)
    const { user, auth } = open()

    await fillAndSubmit(user)

    expect(api.post).toHaveBeenCalledWith('/auth/change-password', {
      currentPassword: 'old-pass',
      newPassword: 'new-pass',
      confirmNewPassword: 'new-pass',
    })
    expect(getLoginNotice()).toBe('passwordChanged')
    expect(auth.logout).toHaveBeenCalledTimes(1)
  })

  it('given Auth.InvalidCredentials when the submit fails then shows the current-password error', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'Auth.InvalidCredentials', 'bad'))
    const { user } = open()

    await fillAndSubmit(user)

    expect(await screen.findByText(t('profile.error.currentWrong'))).toBeVisible()
  })

  it('given Auth.WeakPassword when the submit fails then shows the new-password error', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'Auth.WeakPassword', 'weak'))
    const { user } = open()

    await fillAndSubmit(user)

    expect(await screen.findByText(t('profile.error.newWeak'))).toBeVisible()
  })

  it('given Auth.PasswordsDoNotMatch when the submit fails then shows the confirm error', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'Auth.PasswordsDoNotMatch', 'mismatch'))
    const { user } = open()

    await fillAndSubmit(user)

    expect(await screen.findByText(t('auth.error.PasswordsDoNotMatch'))).toBeVisible()
  })

  it('given Member.PasswordRequired when the submit fails then shows the new-password error', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'Member.PasswordRequired', 'req'))
    const { user } = open()

    await fillAndSubmit(user)

    expect(await screen.findByText(t('profile.error.newRequired'))).toBeVisible()
  })

  it('given Network.Unreachable when the submit fails then shows the network message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(0, 'Network.Unreachable', 'net'))
    const { user } = open()

    await fillAndSubmit(user)

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given an unknown api error when the submit fails then shows its message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(500, 'Http.500', 'server side'))
    const { user } = open()

    await fillAndSubmit(user)

    expect(await screen.findByText('server side')).toBeVisible()
  })

  it('given a non-api error when the submit fails then shows the unexpected error', async () => {
    vi.mocked(api.post).mockRejectedValue(new Error('oops'))
    const { user } = open()

    await fillAndSubmit(user)

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
