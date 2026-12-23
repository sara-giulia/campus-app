import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { Card, Chip, PageHeader } from './Layout'

describe('Card', () => {
  it('given no className when rendered then uses just the card class', () => {
    const { container } = render(<Card>body</Card>)
    expect(container.firstChild).toHaveClass('card')
  })

  it('given a className when rendered then appends it to card', () => {
    const { container } = render(<Card className="pad">body</Card>)
    expect(container.firstChild).toHaveClass('card', 'pad')
  })
})

describe('PageHeader', () => {
  it('given only a title when rendered then shows just the title', () => {
    render(<PageHeader title="Hello" />)
    expect(screen.getByRole('heading', { name: 'Hello' })).toBeVisible()
    expect(document.querySelector('.page-header__eyebrow')).toBeNull()
    expect(document.querySelector('.page-header__lead')).toBeNull()
  })

  it('given all props when rendered then shows every piece', () => {
    render(<PageHeader title="T" eyebrow="E" lead="L" actions={<button>A</button>} />)
    expect(screen.getByText('E')).toBeVisible()
    expect(screen.getByText('L')).toBeVisible()
    expect(screen.getByRole('button', { name: 'A' })).toBeVisible()
  })
})

describe('Chip', () => {
  it('given active false when rendered then uses the plain chip class', () => {
    const { container } = render(<Chip>text</Chip>)
    expect(container.firstChild).toHaveClass('chip')
    expect(container.firstChild).not.toHaveClass('chip--active')
  })

  it('given active true when rendered then also uses the active class', () => {
    const { container } = render(<Chip active>text</Chip>)
    expect(container.firstChild).toHaveClass('chip', 'chip--active')
  })
})
