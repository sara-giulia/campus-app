import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../../test/render'
import { Logo, LogoMark } from './Logo'

describe('Logo', () => {
  it('when rendered then shows the wordmark next to the mark', () => {
    renderPage(<Logo />)

    expect(screen.getByText('campusmarket')).toBeVisible()
  })
})

describe('LogoMark', () => {
  it('when rendered with the default size then draws a decorative svg hidden from assistive tech', () => {
    const { container } = renderPage(<LogoMark />)

    const svg = container.querySelector('svg')
    expect(svg).not.toBeNull()
    expect(svg).toHaveAttribute('aria-hidden', 'true')
    expect(svg).toHaveAttribute('width', '30')
    expect(svg).toHaveAttribute('height', '30')
  })

  it('given a custom size when rendered then draws the svg at that size', () => {
    const { container } = renderPage(<LogoMark size={48} />)

    const svg = container.querySelector('svg')
    expect(svg).toHaveAttribute('width', '48')
    expect(svg).toHaveAttribute('height', '48')
  })
})
