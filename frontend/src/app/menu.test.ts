import { describe, expect, it } from 'vitest'
import { menuItems } from './menu'

describe('menu', () => {
  it('given the menu when read then has unique paths', () => {
    const paths = menuItems.map((item) => item.to)

    expect(new Set(paths).size).toBe(paths.length)
  })

  it('given the menu when read then includes the home link visible to everyone', () => {
    const home = menuItems.find((item) => item.to === '/')

    expect(home).toEqual({ to: '/', label: 'menu.home', show: 'always' })
  })

  it('given the menu when read then marks the admin entry for the Admin role only', () => {
    const admin = menuItems.find((item) => item.to === '/admin')

    expect(admin?.show).toBe('Admin')
    expect(admin?.place).toBe('account')
  })

  it('given the menu when read then places the register link for guests only', () => {
    const register = menuItems.find((item) => item.to === '/register')

    expect(register?.show).toBe('guest')
  })

  it('given the members link when read then is marked end for exact path match', () => {
    const members = menuItems.find((item) => item.to === '/members')

    expect(members?.end).toBe(true)
  })
})
