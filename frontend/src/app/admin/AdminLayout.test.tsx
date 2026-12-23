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

  it('given the tab bar is wider than the viewport when the active link is offset then it scrolls the bar to center it', () => {
    // jsdom's layout is 0×0, so the scroll branch would normally early-return. Stub the sizes and
    // bounding boxes so scrollWidth > clientWidth and the active tab sits off-centre.
    const original = {
      scrollWidth: Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'scrollWidth'),
      clientWidth: Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'clientWidth'),
      getBoundingClientRect: HTMLElement.prototype.getBoundingClientRect,
    }
    Object.defineProperty(HTMLElement.prototype, 'scrollWidth', { configurable: true, get: () => 600 })
    Object.defineProperty(HTMLElement.prototype, 'clientWidth', { configurable: true, get: () => 200 })
    HTMLElement.prototype.getBoundingClientRect = function () {
      if (this.classList.contains('admin__link') && this.classList.contains('active')) {
        return { left: 400, top: 0, right: 500, bottom: 40, width: 100, height: 40, x: 400, y: 0, toJSON: () => ({}) } as DOMRect
      }
      return { left: 0, top: 0, right: 200, bottom: 40, width: 200, height: 40, x: 0, y: 0, toJSON: () => ({}) } as DOMRect
    }

    try {
      renderPage(<AdminLayout />, { route: '/admin', member: ADMIN })
      const nav = document.querySelector<HTMLElement>('.admin__nav')!
      expect(nav.scrollLeft).toBeGreaterThan(0)
    } finally {
      if (original.scrollWidth) Object.defineProperty(HTMLElement.prototype, 'scrollWidth', original.scrollWidth)
      if (original.clientWidth) Object.defineProperty(HTMLElement.prototype, 'clientWidth', original.clientWidth)
      HTMLElement.prototype.getBoundingClientRect = original.getBoundingClientRect
    }
  })
})
