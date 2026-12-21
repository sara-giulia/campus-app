import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { NotFoundPage } from './NotFoundPage'

describe('NotFoundPage', () => {
  it('when the page opens then shows the 404 title text and a link back to the home page', () => {
    renderPage(<NotFoundPage />)

    expect(screen.getByText('404')).toBeVisible()
    expect(screen.getByRole('heading', { name: t('notFound.title') })).toBeVisible()
    expect(screen.getByText(t('notFound.text'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('notFound.back') })).toHaveAttribute('href', '/')
  })
})
