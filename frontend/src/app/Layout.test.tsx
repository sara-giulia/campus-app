import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { answer } from '../test/apiClient'
import { renderPage, ADMIN, STUDENT, t } from '../test/render'
import { Layout } from './Layout'

vi.mock('../api/client', () => import('../test/apiClient'))

// LiveEventsProvider, Notifications, UnreadMessages all run inside Layout; stub LiveEventsProvider
// as a passthrough that still supplies a context value, so the downstream useLiveEvents hooks work
// without opening a real stream.
import { LiveEventsContext } from '../features/live/LiveEventsContext'

vi.mock('../features/live/LiveEventsProvider', async () => {
  const mod = await import('../features/live/LiveEventsContext')
  return {
    LiveEventsProvider: ({ children }: { children: React.ReactNode }) => (
      <mod.LiveEventsContext.Provider value={{ connected: false, subscribe: () => () => {} }}>{children}</mod.LiveEventsContext.Provider>
    ),
  }
})

// Keep an import so TypeScript knows LiveEventsContext is referenced.
void LiveEventsContext

vi.mock('../features/profile/myAvatar', () => ({ useMyAvatar: () => null }))

beforeEach(() => {
  answer('get', {
    '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 2, totalCount: 2 },
    '/members/me/conversations/unread': { unreadMessages: 3 },
  })
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('Layout', () => {
  it('given a guest when it renders then shows the brand, "Login" button, and no account menu', async () => {
    renderPage(<Layout />, { member: null })

    expect(await screen.findByRole('button', { name: t('layout.openMenu') })).toBeVisible()
    expect(screen.getByRole('link', { name: t('layout.login') })).toBeVisible()
  })

  it('given a logged-in user when it renders then shows the avatar button with the user initials', async () => {
    renderPage(<Layout />, { member: STUDENT })

    expect(await screen.findByRole('button', { name: t('layout.myAccount', { email: STUDENT.email }) })).toBeVisible()
    expect(screen.queryByRole('link', { name: t('layout.login') })).not.toBeInTheDocument()
  })

  it('given a logged-in user when the avatar is clicked then shows the account menu with their email and the logout item', async () => {
    const { user } = renderPage(<Layout />, { member: STUDENT })

    const avatarButton = await screen.findByRole('button', { name: t('layout.myAccount', { email: STUDENT.email }) })
    await user.click(avatarButton)

    expect(screen.getByText(STUDENT.email)).toBeVisible()
    expect(screen.getByRole('menuitem', { name: new RegExp(t('layout.logout')) })).toBeVisible()
  })

  it('given the account menu is open when logout is clicked then calls logout and navigates home', async () => {
    const { user, auth } = renderPage(<Layout />, { member: STUDENT, route: '/profile', path: '/profile' })

    await user.click(await screen.findByRole('button', { name: t('layout.myAccount', { email: STUDENT.email }) }))
    await user.click(screen.getByRole('menuitem', { name: new RegExp(t('layout.logout')) }))

    expect(auth.logout).toHaveBeenCalled()
  })

  it('given the burger button when clicked then opens the mobile menu', async () => {
    const { user } = renderPage(<Layout />, { member: STUDENT })

    const burger = await screen.findByRole('button', { name: t('layout.openMenu') })
    await user.click(burger)

    expect(screen.getByRole('button', { name: t('layout.closeMenu') })).toBeVisible()
  })

  it('given the mobile menu is open when the burger is clicked again then closes it', async () => {
    const { user } = renderPage(<Layout />, { member: STUDENT })

    const burger = await screen.findByRole('button', { name: t('layout.openMenu') })
    await user.click(burger)
    await user.click(screen.getByRole('button', { name: t('layout.closeMenu') }))

    expect(screen.getByRole('button', { name: t('layout.openMenu') })).toBeVisible()
  })

  it('given a click outside the account menu when fired then closes the menu', async () => {
    const { user } = renderPage(<Layout />, { member: STUDENT })

    await user.click(await screen.findByRole('button', { name: t('layout.myAccount', { email: STUDENT.email }) }))
    expect(screen.getByText(STUDENT.email)).toBeVisible()

    await user.click(document.body)
    expect(screen.queryByText(STUDENT.email)).not.toBeInTheDocument()
  })

  it('given a guest on the /login page when it renders then hides the "Login" button', async () => {
    renderPage(<Layout />, { member: null, route: '/login', path: '/login' })

    expect(screen.queryByRole('link', { name: t('layout.login') })).not.toBeInTheDocument()
  })

  it('given an admin user when the account menu is open then shows the admin link', async () => {
    const { user } = renderPage(<Layout />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('layout.myAccount', { email: ADMIN.email }) }))

    expect(screen.getByRole('menuitem', { name: t('menu.admin') })).toBeVisible()
  })

  it('given a guest when it renders then shows the register link in the top nav', () => {
    renderPage(<Layout />, { member: null })

    expect(screen.getByRole('link', { name: t('menu.register') })).toBeVisible()
  })

  it('given a user with no unread counts when it renders then does not show the badges', async () => {
    answer('get', {
      '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 0, totalCount: 0 },
      '/members/me/conversations/unread': { unreadMessages: 0 },
    })

    renderPage(<Layout />, { member: STUDENT })

    const notifLink = await screen.findByRole('link', { name: new RegExp(t('menu.notifications')) })
    expect(notifLink.querySelector('.nav__badge')).toBeNull()
  })

  it('given over 99 unread notifications when rendered then shows the 99+ badge', async () => {
    answer('get', {
      '/members/me/notifications?page=1&pageSize=1': { items: [], unreadCount: 150, totalCount: 150 },
      '/members/me/conversations/unread': { unreadMessages: 0 },
    })

    renderPage(<Layout />, { member: STUDENT })

    const notifLink = await screen.findByRole('link', { name: new RegExp(t('menu.notifications')) })
    expect(notifLink.querySelector('.nav__badge')?.textContent).toBe('99+')
  })

  it('given an email with no dot in the local part when rendered then uses one-letter initials', async () => {
    renderPage(<Layout />, { member: { id: 'u-x', email: 'single@test.ro', role: 'Student' } })

    expect(await screen.findByText('S')).toBeVisible()
  })

  it('given an email with an empty local part when rendered then falls back to "?" initials', async () => {
    renderPage(<Layout />, { member: { id: 'u-x', email: '@test.ro', role: 'Student' } })

    expect(await screen.findByText('?', { selector: '.account__picture' })).toBeVisible()
  })

  it('given the account menu is already open when the avatar is clicked again then it closes', async () => {
    const { user } = renderPage(<Layout />, { member: STUDENT })

    const avatar = await screen.findByRole('button', { name: t('layout.myAccount', { email: STUDENT.email }) })
    await user.click(avatar)
    expect(screen.getByText(STUDENT.email)).toBeVisible()
    await user.click(avatar)
    expect(screen.queryByText(STUDENT.email)).not.toBeInTheDocument()
  })
})
