import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { TextField } from './TextField'

describe('TextField', () => {
  it('given a label and hint when rendered then describes the input by its hint', () => {
    renderPage(<TextField label="Email" hint="your@school.ro" />)
    const input = screen.getByLabelText('Email')
    expect(input).toHaveAccessibleDescription('your@school.ro')
  })

  it('given an error when rendered then the field is marked invalid and the error replaces the hint', () => {
    renderPage(<TextField label="Email" hint="ignored" error="required" />)
    const input = screen.getByLabelText('Email')
    expect(input).toHaveAttribute('aria-invalid', 'true')
    expect(input).toHaveAccessibleDescription('required')
  })

  it('given a password field when the show button is clicked then toggles the input type and the button label', async () => {
    const { user } = renderPage(<TextField label="Parola" type="password" />)

    const input = screen.getByLabelText('Parola') as HTMLInputElement
    expect(input.type).toBe('password')

    await user.click(screen.getByRole('button', { name: t('ui.showPassword') }))
    expect(input.type).toBe('text')

    await user.click(screen.getByRole('button', { name: t('ui.hidePassword') }))
    expect(input.type).toBe('password')
  })

  it('given a custom id when rendered then the label points to it', () => {
    renderPage(<TextField label="X" id="my-input" />)
    expect(screen.getByLabelText('X')).toHaveAttribute('id', 'my-input')
  })
})
