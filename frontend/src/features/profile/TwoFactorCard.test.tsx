import { useState } from 'react'
import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { updateTwoFactor } from '../../api/auth'
import { renderPage, t } from '../../test/render'
import { TwoFactorCard } from './TwoFactorCard'

vi.mock('../../api/auth', () => ({ updateTwoFactor: vi.fn() }))

function Harness(props: { role: 'Student' | 'Admin'; enabled: boolean; required: boolean; onToggled?: (enabled: boolean, required: boolean) => void }) {
  const [enabled, setEnabled] = useState(props.enabled)
  const [required, setRequired] = useState(props.required)
  return (
    <TwoFactorCard
      role={props.role}
      enabled={enabled}
      required={required}
      onToggled={(e, r) => {
        setEnabled(e)
        setRequired(r)
        props.onToggled?.(e, r)
      }}
    />
  )
}

function open(props: Partial<React.ComponentProps<typeof TwoFactorCard>> = {}) {
  const onToggled = vi.fn()
  const defaults = { role: 'Student' as const, enabled: false, required: false }
  return { onToggled, ...renderPage(<Harness {...defaults} {...props} onToggled={onToggled} />) }
}

describe('TwoFactorCard', () => {
  it('given an admin when the card is shown then it is read-only and shows the always-on notice', () => {
    open({ role: 'Admin', enabled: true, required: true })

    expect(screen.getByText(t('profile.twoFactor.adminAlwaysOn'))).toBeVisible()
    expect(screen.queryByLabelText(t('profile.password.current'))).toBeNull()
  })

  it('given a student with 2FA off when submitted with a password then enables it', async () => {
    vi.mocked(updateTwoFactor).mockResolvedValue(undefined)
    const { user, onToggled } = open({ enabled: false })

    await user.type(screen.getByLabelText(t('profile.password.current')), 'pw')
    await user.click(screen.getByRole('button', { name: t('profile.twoFactor.enable') }))

    expect(updateTwoFactor).toHaveBeenCalledWith({ enabled: true, currentPassword: 'pw' })
    expect(onToggled).toHaveBeenCalledWith(true, true)
    expect(await screen.findByText(t('profile.twoFactor.enabled'))).toBeVisible()
  })

  it('given a student with 2FA on when submitted then disables it', async () => {
    vi.mocked(updateTwoFactor).mockResolvedValue(undefined)
    const { user, onToggled } = open({ enabled: true })

    await user.type(screen.getByLabelText(t('profile.password.current')), 'pw')
    await user.click(screen.getByRole('button', { name: t('profile.twoFactor.disable') }))

    expect(updateTwoFactor).toHaveBeenCalledWith({ enabled: false, currentPassword: 'pw' })
    expect(onToggled).toHaveBeenCalledWith(false, false)
    expect(await screen.findByText(t('profile.twoFactor.disabled'))).toBeVisible()
  })

  it('given no password when the submit button is inspected then it is disabled', () => {
    open({ enabled: false })

    expect(screen.getByRole('button', { name: t('profile.twoFactor.enable') })).toBeDisabled()
  })

  it('given Auth.InvalidCredentials when the toggle fails then shows the current-password error', async () => {
    vi.mocked(updateTwoFactor).mockRejectedValue(new ApiError(400, 'Auth.InvalidCredentials', 'bad'))
    const { user } = open({ enabled: false })

    await user.type(screen.getByLabelText(t('profile.password.current')), 'pw')
    await user.click(screen.getByRole('button', { name: t('profile.twoFactor.enable') }))

    expect(await screen.findByText(t('profile.error.currentWrong'))).toBeVisible()
  })

  it('given Network.Unreachable when the toggle fails then shows the network message', async () => {
    vi.mocked(updateTwoFactor).mockRejectedValue(new ApiError(0, 'Network.Unreachable', 'nope'))
    const { user } = open({ enabled: false })

    await user.type(screen.getByLabelText(t('profile.password.current')), 'pw')
    await user.click(screen.getByRole('button', { name: t('profile.twoFactor.enable') }))

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given an unknown api error when the toggle fails then shows its message', async () => {
    vi.mocked(updateTwoFactor).mockRejectedValue(new ApiError(500, 'Http.500', 'server oops'))
    const { user } = open({ enabled: false })

    await user.type(screen.getByLabelText(t('profile.password.current')), 'pw')
    await user.click(screen.getByRole('button', { name: t('profile.twoFactor.enable') }))

    expect(await screen.findByText('server oops')).toBeVisible()
  })

  it('given a non-api error when the toggle fails then shows the unexpected error', async () => {
    vi.mocked(updateTwoFactor).mockRejectedValue(new Error('boom'))
    const { user } = open({ enabled: false })

    await user.type(screen.getByLabelText(t('profile.password.current')), 'pw')
    await user.click(screen.getByRole('button', { name: t('profile.twoFactor.enable') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
