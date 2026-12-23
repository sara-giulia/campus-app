import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { Pagination } from './Pagination'

describe('Pagination', () => {
  it('given totalPages <= 1 when rendered then shows nothing', () => {
    const { container } = renderPage(<Pagination page={1} totalPages={1} onChange={vi.fn()} />)
    expect(container).toBeEmptyDOMElement()
  })

  it('given several pages when the user clicks a number then calls onChange with it', async () => {
    const onChange = vi.fn()
    const { user } = renderPage(<Pagination page={1} totalPages={3} onChange={onChange} />)
    await user.click(screen.getByRole('button', { name: '2' }))
    expect(onChange).toHaveBeenCalledWith(2)
  })

  it('given the user is on page 1 when rendered then previous is disabled', () => {
    renderPage(<Pagination page={1} totalPages={3} onChange={vi.fn()} />)
    expect(screen.getByRole('button', { name: t('pagination.previous') })).toBeDisabled()
  })

  it('given the user is on the last page when rendered then next is disabled', () => {
    renderPage(<Pagination page={3} totalPages={3} onChange={vi.fn()} />)
    expect(screen.getByRole('button', { name: t('pagination.next') })).toBeDisabled()
  })

  it('given previous and next are enabled when clicked then calls onChange with the new page', async () => {
    const onChange = vi.fn()
    const { user } = renderPage(<Pagination page={2} totalPages={3} onChange={onChange} />)
    await user.click(screen.getByRole('button', { name: t('pagination.previous') }))
    expect(onChange).toHaveBeenLastCalledWith(1)
    await user.click(screen.getByRole('button', { name: t('pagination.next') }))
    expect(onChange).toHaveBeenLastCalledWith(3)
  })

  it('given many pages when rendered then shows a gap between the extremes and the current page', () => {
    renderPage(<Pagination page={5} totalPages={10} onChange={vi.fn()} />)
    expect(document.querySelectorAll('.pagination__gap').length).toBeGreaterThan(0)
  })

  it('given the current page in the middle when rendered then marks it with aria-current="page"', () => {
    renderPage(<Pagination page={3} totalPages={5} onChange={vi.fn()} />)
    const current = screen.getByRole('button', { name: '3' })
    expect(current).toHaveAttribute('aria-current', 'page')
  })
})
