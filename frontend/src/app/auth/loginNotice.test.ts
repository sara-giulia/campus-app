import { afterEach, describe, expect, it, vi } from 'vitest'
import { clearLoginNotice, getLoginNotice, setLoginNotice } from './loginNotice'

afterEach(() => {
  sessionStorage.clear()
})

describe('loginNotice', () => {
  it('given a notice is set when read then returns it', () => {
    setLoginNotice('passwordChanged')
    expect(getLoginNotice()).toBe('passwordChanged')
  })

  it('given no notice when read then returns null', () => {
    expect(getLoginNotice()).toBeNull()
  })

  it('given a notice when cleared then it is gone', () => {
    setLoginNotice('passwordChanged')
    clearLoginNotice()
    expect(getLoginNotice()).toBeNull()
  })

  it('given an unknown value in storage when read then returns null', () => {
    sessionStorage.setItem('campusmarket.loginNotice', 'something-else')
    expect(getLoginNotice()).toBeNull()
  })

  it('given sessionStorage.setItem throws when setLoginNotice is called then it does not throw', () => {
    const spy = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    expect(() => setLoginNotice('passwordChanged')).not.toThrow()
    spy.mockRestore()
  })

  it('given sessionStorage.getItem throws when getLoginNotice is called then returns null', () => {
    const spy = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    expect(getLoginNotice()).toBeNull()
    spy.mockRestore()
  })

  it('given sessionStorage.removeItem throws when clearLoginNotice is called then it does not throw', () => {
    const spy = vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    expect(() => clearLoginNotice()).not.toThrow()
    spy.mockRestore()
  })
})
