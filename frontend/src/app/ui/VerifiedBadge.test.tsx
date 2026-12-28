import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { VerifiedBadge } from './VerifiedBadge'
import { applyLanguage } from '../../i18n/store'

describe('VerifiedBadge', () => {
  it('given default size when rendered then shows the Romanian label and small class', () => {
    applyLanguage('ro')
    const { container } = render(<VerifiedBadge />)
    expect(screen.getByText('Student verificat')).toBeInTheDocument()
    const wrapper = container.querySelector('.verified-badge')
    expect(wrapper).toHaveClass('verified-badge--sm')
    expect(wrapper).toHaveAttribute('aria-label', expect.stringContaining('@info.uaic.ro'))
    const svg = wrapper?.querySelector('svg')
    expect(svg).not.toBeNull()
    expect(svg?.getAttribute('width')).toBe('12')
  })

  it('given md size when rendered then shows the medium class and a larger icon', () => {
    applyLanguage('ro')
    const { container } = render(<VerifiedBadge size="md" />)
    expect(container.querySelector('.verified-badge--md')).not.toBeNull()
    expect(container.querySelector('svg')?.getAttribute('width')).toBe('16')
  })

  it('given English when rendered then shows the English label and tooltip', () => {
    applyLanguage('en')
    const { container } = render(<VerifiedBadge />)
    expect(screen.getByText('Verified student')).toBeInTheDocument()
    expect(container.querySelector('.verified-badge')?.getAttribute('title')).toContain('university email')
  })
})
