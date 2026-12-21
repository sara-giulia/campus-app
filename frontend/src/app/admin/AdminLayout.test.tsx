import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, ADMIN, STUDENT, t } from '../../test/render'
import { AdminLayout } from './AdminLayout'

describe('AdminLayout', () => {
  it('given a visitor when the layout opens then redirects to login', () => {
    const { router } = renderPage(<AdminLayout />, {
      route: '/admin',
      routes: [{ path: '/login', element: <p>login</p> }],
    })

    expect(router.state.location.pathname).toBe('/login')
  })

  it('given a student when the layout opens then redirects to the home page', () => {
    const { router } = renderPage(<AdminLayout />, {
      route: '/admin',
      member: STUDENT,
      routes: [{ path: '/', element: <p>home</p> }],
    })

    expect(router.state.location.pathname).toBe('/')
  })

  it('given an admin when the layout opens then shows the admin navigation', () => {
    renderPage(<AdminLayout />, { route: '/admin', member: ADMIN })

    expect(screen.getByRole('navigation', { name: t('admin.navLabel') })).toBeVisible()
    expect(screen.getByText(t('menu.admin'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('menu.dashboard') })).toHaveAttribute('href', '/admin')
    expect(screen.getByRole('link', { name: t('menu.metrics') })).toHaveAttribute('href', '/admin/metrics')
  })
})
