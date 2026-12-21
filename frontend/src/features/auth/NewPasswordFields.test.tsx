import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { NewPasswordFields } from './NewPasswordFields'

function open(overrides: Partial<React.ComponentProps<typeof NewPasswordFields>> = {}) {
  const onPasswordChange = vi.fn()
  const onConfirmPasswordChange = vi.fn()
  const props: React.ComponentProps<typeof NewPasswordFields> = {
    passwordLabel: t('login.password'),
    password: '',
    confirmPassword: '',
    onPasswordChange,
    onConfirmPasswordChange,
    errors: {},
    ...overrides,
  }
  return { onPasswordChange, onConfirmPasswordChange, ...renderPage(<NewPasswordFields {...props} />) }
}

describe('NewPasswordFields', () => {
  it('when rendered then shows the new password and confirm password fields with the password hint', () => {
    open()

    expect(screen.getByLabelText(t('login.password'))).toBeVisible()
    expect(screen.getByLabelText(t('auth.confirmPassword'))).toBeVisible()
    expect(screen.getByText(t('auth.passwordHint'))).toBeVisible()
  })

  it('when the user types in the password then calls onPasswordChange with the value', async () => {
    const { user, onPasswordChange } = open()

    await user.type(screen.getByLabelText(t('login.password')), 'parola1234')

    expect(onPasswordChange).toHaveBeenCalled()
    expect(onPasswordChange.mock.calls.map((call) => call[0]).join('')).toBe('parola1234')
  })

  it('when the user types in the confirm password then calls onConfirmPasswordChange with the value', async () => {
    const { user, onConfirmPasswordChange } = open()

    await user.type(screen.getByLabelText(t('auth.confirmPassword')), 'ab')

    expect(onConfirmPasswordChange).toHaveBeenCalled()
  })

  it('given errors when rendered then shows the password and confirm errors', () => {
    open({ errors: { password: 'prea scurtă', confirmPassword: 'nu coincid' } })

    expect(screen.getByText('prea scurtă')).toBeVisible()
    expect(screen.getByText('nu coincid')).toBeVisible()
  })
})
