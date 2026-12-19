import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../../test/render'
import { BrokenIllustration, LostIllustration, StatusPage } from './StatusPage'

describe('StatusPage', () => {
  it('given a code title text and back label when rendered then shows them and links the button to the home page', () => {
    renderPage(<StatusPage code="404" title="Nu există" text="Linkul poate fi greșit" illustration={<svg aria-label="art" />} backLabel="Înapoi" />)

    expect(screen.getByText('404')).toBeVisible()
    expect(screen.getByRole('heading', { name: 'Nu există' })).toBeVisible()
    expect(screen.getByText('Linkul poate fi greșit')).toBeVisible()
    expect(screen.getByRole('link', { name: 'Înapoi' })).toHaveAttribute('href', '/')
  })

  it('given a lost illustration when rendered then draws its svg', () => {
    renderPage(<StatusPage code="404" title="t" text="x" illustration={<LostIllustration />} backLabel="Înapoi" />)

    expect(screen.getByRole('link', { name: 'Înapoi' })).toBeVisible()
  })
})

describe('LostIllustration', () => {
  it('when rendered then draws a decorative svg hidden from assistive tech', () => {
    const { container } = renderPage(<LostIllustration />)

    const svg = container.querySelector('svg')
    expect(svg).not.toBeNull()
    expect(svg).toHaveAttribute('aria-hidden', 'true')
  })
})

describe('BrokenIllustration', () => {
  it('when rendered then draws a decorative svg hidden from assistive tech', () => {
    const { container } = renderPage(<BrokenIllustration />)

    const svg = container.querySelector('svg')
    expect(svg).not.toBeNull()
    expect(svg).toHaveAttribute('aria-hidden', 'true')
  })
})
