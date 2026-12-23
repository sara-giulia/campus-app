import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { Loading, Spinner } from './Spinner'

describe('Spinner', () => {
  it('given large=false (default) when rendered then uses the plain class', () => {
    const { container } = render(<Spinner />)
    expect(container.firstChild).toHaveClass('spinner')
    expect(container.firstChild).not.toHaveClass('spinner--lg')
  })

  it('given large=true when rendered then uses the lg class', () => {
    const { container } = render(<Spinner large />)
    expect(container.firstChild).toHaveClass('spinner--lg')
  })
})

describe('Loading', () => {
  it('given custom text when rendered then shows that text', () => {
    renderPage(<Loading text="Custom message" />)
    expect(screen.getByText('Custom message')).toBeVisible()
  })

  it('given no text when rendered then shows the default label', () => {
    renderPage(<Loading />)
    expect(screen.getByText(t('ui.loading'))).toBeVisible()
  })
})
