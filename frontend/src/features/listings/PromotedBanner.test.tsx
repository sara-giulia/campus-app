import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { PromotedBanner } from './PromotedBanner'

describe('PromotedBanner', () => {
  it('given no promoted query when rendered then shows nothing', () => {
    const { container } = renderPage(<PromotedBanner />, { route: '/my/listings', path: '/my/listings' })
    expect(container).toBeEmptyDOMElement()
  })

  it('given promoted=1 when rendered then shows the success message', () => {
    renderPage(<PromotedBanner />, { route: '/my/listings?promoted=1', path: '/my/listings' })
    expect(screen.getByText(t('myListings.promoteSuccess'))).toBeVisible()
  })

  it('given promoted=0 when rendered then shows the cancelled message', () => {
    renderPage(<PromotedBanner />, { route: '/my/listings?promoted=0', path: '/my/listings' })
    expect(screen.getByText(t('myListings.promoteCancelled'))).toBeVisible()
  })

  it('given a dismissible banner when the user clicks dismiss then removes the query parameter', async () => {
    const { user, router } = renderPage(<PromotedBanner />, { route: '/my/listings?promoted=1&tab=active', path: '/my/listings' })
    await user.click(screen.getByRole('button', { name: t('myListings.dismissBanner') }))
    expect(router.state.location.search).not.toContain('promoted')
    expect(router.state.location.search).toContain('tab=active')
  })
})
