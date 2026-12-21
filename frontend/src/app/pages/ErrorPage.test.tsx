import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ErrorPage } from './ErrorPage'

describe('ErrorPage', () => {
  it('when the page opens then shows the error title text and a link back to the home page', () => {
    renderPage(<ErrorPage />)

    expect(screen.getByText(t('errorPage.code'))).toBeVisible()
    expect(screen.getByRole('heading', { name: t('errorPage.title') })).toBeVisible()
    expect(screen.getByText(t('errorPage.text'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('errorPage.back') })).toHaveAttribute('href', '/')
  })
})
