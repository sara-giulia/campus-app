import { render, screen, waitFor } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthState } from '../../app/auth/AuthContext'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import { renderPage, STUDENT, t } from '../../test/render'
import { LogoutPage } from './LogoutPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('LogoutPage', () => {
  it('when the page opens then calls logout and navigates to the home page', async () => {
    const { auth, router } = renderPage(<LogoutPage />, {
      route: '/logout',
      member: STUDENT,
      routes: [{ path: '/', element: <p>home</p> }],
    })
    auth.logout.mockResolvedValue(undefined)

    expect(screen.getByText(t('auth.logout.closing'))).toBeVisible()
    await waitFor(() => {
      expect(auth.logout).toHaveBeenCalledTimes(1)
      expect(router.state.location.pathname).toBe('/')
    })
  })

  it('given logout fails when the page opens then still navigates to the home page', async () => {
    const { auth, router } = renderPage(<LogoutPage />, {
      route: '/logout',
      member: STUDENT,
      routes: [{ path: '/', element: <p>home</p> }],
    })
    auth.logout.mockRejectedValue(new Error('server down'))

    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/')
    })
  })

  it('given the effect re-fires (e.g. React StrictMode) then logout is called only once', async () => {
    // Build a tree we can re-render in place, so the ran.current guard is exercised when the effect
    // re-runs with new deps.
    const logout = vi.fn<AuthState['logout']>().mockResolvedValue(undefined)
    const makeAuth = (): AuthState => ({
      user: STUDENT,
      login: vi.fn<AuthState['login']>(),
      googleSignIn: vi.fn<AuthState['googleSignIn']>(),
      verifyTwoFactorCode: vi.fn<AuthState['verifyTwoFactorCode']>(),
      logout,
    })
    const Wrap = ({ auth }: { auth: AuthState }) => {
      const router = createMemoryRouter(
        [
          { path: '/logout', element: <LogoutPage /> },
          { path: '/', element: <p>home</p> },
        ],
        { initialEntries: ['/logout'] },
      )
      return (
        <LanguageProvider>
          <AuthContext.Provider value={auth}>
            <RouterProvider router={router} />
          </AuthContext.Provider>
        </LanguageProvider>
      )
    }
    const { rerender } = render(<Wrap auth={makeAuth()} />)
    // Force the effect to re-run by changing the identity of the auth state object (logout stays the same mock).
    rerender(<Wrap auth={makeAuth()} />)
    await waitFor(() => expect(logout).toHaveBeenCalled())
    // The ran.current guard keeps logout from being called multiple times even across re-renders.
    expect(logout.mock.calls.length).toBeLessThanOrEqual(1)
  })
})
