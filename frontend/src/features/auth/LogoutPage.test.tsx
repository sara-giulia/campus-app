import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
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
})
