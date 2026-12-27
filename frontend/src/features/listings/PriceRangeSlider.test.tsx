import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { PriceRangeSlider } from './PriceRangeSlider'

function open(partial: Partial<React.ComponentProps<typeof PriceRangeSlider>> = {}) {
  const props: React.ComponentProps<typeof PriceRangeSlider> = {
    min: 0,
    max: 100,
    step: 10,
    from: 20,
    to: 80,
    onChange: vi.fn(),
    labelMin: 'min',
    labelMax: 'max',
    captionMin: 'de la',
    captionMax: 'până la',
    ...partial,
  }
  const result = render(<PriceRangeSlider {...props} />)
  return { ...result, props, user: userEvent.setup() }
}

describe('PriceRangeSlider', () => {
  it('given a normal range when the + step on min is clicked then it moves the from value up', async () => {
    const onChange = vi.fn()
    const { user } = open({ onChange })
    await user.click(screen.getByRole('button', { name: 'min +' }))
    expect(onChange).toHaveBeenCalledWith(30, 80)
  })

  it('given from is at the minimum when the - step is clicked then it stays at min', async () => {
    const onChange = vi.fn()
    const { user } = open({ from: 0, onChange })
    const btn = screen.getByRole('button', { name: 'min -' })
    expect(btn).toBeDisabled()
    await user.click(btn)
    expect(onChange).not.toHaveBeenCalled()
  })

  it('given the + step on max is clicked then it moves the to value up', async () => {
    const onChange = vi.fn()
    const { user } = open({ to: 50, onChange })
    await user.click(screen.getByRole('button', { name: 'max +' }))
    expect(onChange).toHaveBeenCalledWith(20, 60)
  })

  it('given to is at the maximum when the + step is clicked then the button is disabled', async () => {
    const onChange = vi.fn()
    open({ to: 100, onChange })
    expect(screen.getByRole('button', { name: 'max +' })).toBeDisabled()
  })

  it('given the - step on max is clicked then it moves the to value down', async () => {
    const onChange = vi.fn()
    const { user } = open({ to: 80, from: 20, onChange })
    await user.click(screen.getByRole('button', { name: 'max -' }))
    expect(onChange).toHaveBeenCalledWith(20, 70)
  })

  it('given the lower range slider is moved past the upper when changed then clamps to upper', () => {
    const onChange = vi.fn()
    open({ from: 20, to: 50, onChange })
    const inputs = screen.getAllByRole('slider')
    fireEvent.change(inputs[0]!, { target: { value: '90' } })
    expect(onChange).toHaveBeenCalledWith(50, 50)
  })

  it('given the upper range slider is moved below the lower when changed then clamps to lower', () => {
    const onChange = vi.fn()
    open({ from: 50, to: 80, onChange })
    const inputs = screen.getAllByRole('slider')
    fireEvent.change(inputs[1]!, { target: { value: '10' } })
    expect(onChange).toHaveBeenCalledWith(50, 50)
  })

  it('given to >= max when rendered then shows the "max+" label', () => {
    open({ to: 100 })
    expect(screen.getByText('100+ lei')).toBeInTheDocument()
  })

  it('given to < max when rendered then shows the plain lei label', () => {
    open({ to: 50 })
    expect(screen.getByText('50 lei')).toBeInTheDocument()
  })

  it('given min equals max when rendered then renders without crashing', () => {
    expect(() => open({ min: 10, max: 10, from: 10, to: 10 })).not.toThrow()
  })

  it('given from above min when the - step on min is clicked then it moves the from value down', async () => {
    const onChange = vi.fn()
    const { user } = open({ from: 50, to: 80, onChange })
    await user.click(screen.getByRole('button', { name: 'min -' }))
    expect(onChange).toHaveBeenCalledWith(40, 80)
  })

  it('given to below max when the + step on max is clicked then it moves the to value up', async () => {
    const onChange = vi.fn()
    const { user } = open({ to: 50, onChange })
    await user.click(screen.getByRole('button', { name: 'max +' }))
    expect(onChange).toHaveBeenCalledWith(20, 60)
  })

  it('given from pinned to the min when the - step fires via fireEvent then onChange is not called', () => {
    const onChange = vi.fn()
    open({ from: 0, to: 80, onChange })
    // Bypass the disabled attribute: the stepFrom internal guard "if (next !== from)" takes the no-op branch.
    fireEvent.click(screen.getByRole('button', { name: 'min -' }))
    expect(onChange).not.toHaveBeenCalled()
  })

  it('given to already at max when the + step fires via fireEvent then onChange is not called', () => {
    const onChange = vi.fn()
    open({ from: 20, to: 100, onChange })
    // Bypass disabled: the stepTo internal guard "if (next !== to)" takes the no-op branch.
    fireEvent.click(screen.getByRole('button', { name: 'max +' }))
    expect(onChange).not.toHaveBeenCalled()
  })
})
