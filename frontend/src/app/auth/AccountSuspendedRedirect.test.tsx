import { describe, expect, it, vi } from 'vitest'
import { renderPage } from '../../test/render'
import { accountSuspended, clearAccountSuspended } from '../../api/suspension'
import { AccountSuspendedRedirect } from './AccountSuspendedRedirect'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('AccountSuspendedRedirect', () => {
  it('given the account becomes suspended when the component is mounted then navigates to the login page', () => {
    const { router } = renderPage(<AccountSuspendedRedirect />, {
      route: '/profile',
      routes: [{ path: '/login', element: <p>login</p> }],
    })

    accountSuspended()

    expect(router.state.location.pathname).toBe('/login')
    clearAccountSuspended()
  })

  it('given the suspension is cleared when the listener fires then stays on the page', () => {
    const { router } = renderPage(<AccountSuspendedRedirect />, { route: '/profile' })

    clearAccountSuspended()

    expect(router.state.location.pathname).toBe('/profile')
  })
})
