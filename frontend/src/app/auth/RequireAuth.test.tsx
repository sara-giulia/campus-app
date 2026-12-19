import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, STUDENT, ADMIN } from '../../test/render'
import { RequireAuth } from './RequireAuth'

function Protected() {
  return <p>secret</p>
}

describe('RequireAuth', () => {
  it('given a visitor when a protected page opens then redirects to login with the from path', () => {
    const { router } = renderPage(
      <RequireAuth>
        <Protected />
      </RequireAuth>,
      { route: '/my/listings?page=2', path: '/my/listings', routes: [{ path: '/login', element: <p>login</p> }] },
    )

    expect(router.state.location.pathname).toBe('/login')
    expect(screen.getByText('login')).toBeVisible()
  })

  it('given a signed-in member when a protected page opens then shows the page', () => {
    renderPage(
      <RequireAuth>
        <Protected />
      </RequireAuth>,
      { route: '/my/listings', member: STUDENT },
    )

    expect(screen.getByText('secret')).toBeVisible()
  })

  it('given a student when an admin-only page opens then redirects to the home page', () => {
    const { router } = renderPage(
      <RequireAuth role="Admin">
        <Protected />
      </RequireAuth>,
      { route: '/admin', member: STUDENT, routes: [{ path: '/', element: <p>home</p> }] },
    )

    expect(router.state.location.pathname).toBe('/')
    expect(screen.getByText('home')).toBeVisible()
  })

  it('given an admin when an admin-only page opens then shows the page', () => {
    renderPage(
      <RequireAuth role="Admin">
        <Protected />
      </RequireAuth>,
      { route: '/admin', member: ADMIN },
    )

    expect(screen.getByText('secret')).toBeVisible()
  })
})
