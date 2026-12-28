import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { PickupConfirmPage } from './PickupConfirmPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function openLoggedIn(token: string) {
  return renderPage(<PickupConfirmPage />, {
    route: `/pickup/confirm?token=${encodeURIComponent(token)}`,
    path: '/pickup/confirm',
    member: STUDENT,
    routes: [{ path: '/listings', element: <div>listings-page</div> }],
  })
}

describe('PickupConfirmPage', () => {
  it('given no token in the url when the page opens then shows the missing-token error', () => {
    renderPage(<PickupConfirmPage />, { route: '/pickup/confirm', path: '/pickup/confirm', member: STUDENT })

    expect(screen.getByText(t('pickupConfirm.missingToken'))).toBeVisible()
  })

  it('given the user is signed out when the page opens then shows the sign-in prompt and link', async () => {
    const { user, router } = renderPage(<PickupConfirmPage />, {
      route: '/pickup/confirm?token=abc.123',
      path: '/pickup/confirm',
      routes: [{ path: '/login', element: <div>login-page</div> }],
    })

    expect(screen.getByText(t('pickupConfirm.signInHint'))).toBeVisible()

    await user.click(screen.getByRole('button', { name: t('pickupConfirm.signIn') }))

    expect(router.state.location.pathname).toBe('/login')
    expect(router.state.location.search).toContain('returnTo=')
    expect(router.state.location.search).toContain('pickup%2Fconfirm')
  })

  it('given the api confirms the pickup when the button is pressed then shows the success card', async () => {
    api.post.mockResolvedValue({ listingId: 'l-1', listingTitle: 'Manual POO' })
    const { user } = openLoggedIn('abc.123')

    await user.click(screen.getByRole('button', { name: t('pickupConfirm.confirm') }))

    expect(await screen.findByText(t('pickupConfirm.doneBody', { title: 'Manual POO' }))).toBeVisible()
    expect(api.post).toHaveBeenCalledWith('/listings/pickup/confirm', { token: 'abc.123' })
  })

  it('given the api fails the confirmation then shows the error and keeps the button', async () => {
    api.post.mockRejectedValue(new ApiError(400, 'PickupToken.Expired', 'expired'))
    const { user } = openLoggedIn('abc.123')

    await user.click(screen.getByRole('button', { name: t('pickupConfirm.confirm') }))

    expect(await screen.findByText(t('error.PickupToken.Expired'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('pickupConfirm.confirm') })).toBeVisible()
  })

  it('given the cancel button on the confirm screen when pressed then goes to listings', async () => {
    api.post.mockResolvedValue({ listingId: 'l-1', listingTitle: 'Manual POO' })
    const { user, router } = openLoggedIn('abc.123')

    await user.click(screen.getByRole('button', { name: t('pickupConfirm.cancel') }))

    expect(router.state.location.pathname).toBe('/listings')
  })

  it('given the "back to listings" button on the success screen when pressed then goes to listings', async () => {
    api.post.mockResolvedValue({ listingId: 'l-1', listingTitle: 'Manual POO' })
    const { user, router } = openLoggedIn('abc.123')
    await user.click(screen.getByRole('button', { name: t('pickupConfirm.confirm') }))

    await user.click(await screen.findByRole('button', { name: t('pickupConfirm.backToListings') }))

    expect(router.state.location.pathname).toBe('/listings')
  })
})
