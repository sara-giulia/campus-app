import { describe, expect, it } from 'vitest'
import { t } from '../../test/render'
import { placePasswordError } from './passwordErrors'

describe('placePasswordError', () => {
  it('given Auth.WeakPassword when placed then returns the password field error', () => {
    expect(placePasswordError('Auth.WeakPassword')).toEqual({ password: t('auth.error.WeakPassword') })
  })

  it('given Auth.PasswordsDoNotMatch when placed then returns the confirm password field error', () => {
    expect(placePasswordError('Auth.PasswordsDoNotMatch')).toEqual({ confirmPassword: t('auth.error.PasswordsDoNotMatch') })
  })

  it('given Member.PasswordRequired when placed then returns the password required field error', () => {
    expect(placePasswordError('Member.PasswordRequired')).toEqual({ password: t('auth.error.PasswordRequired') })
  })

  it('given an unrelated code when placed then returns null', () => {
    expect(placePasswordError('Email.Invalid')).toBeNull()
  })
})
