import { fireEvent, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { OfferAmountForm } from './OfferAmountForm'

function open(onSubmit = vi.fn<(amount: number) => Promise<void>>()) {
  const onCancel = vi.fn()
  const result = renderPage(<OfferAmountForm label="How much" submitText="Send" onSubmit={onSubmit} onCancel={onCancel} />)
  return { ...result, onSubmit, onCancel }
}

describe('OfferAmountForm', () => {
  it('given a valid amount when submitted then calls onSubmit with the parsed number', async () => {
    const onSubmit = vi.fn<(amount: number) => Promise<void>>().mockResolvedValue(undefined)
    const { user } = open(onSubmit)
    await user.type(screen.getByLabelText('How much'), '12,5')
    await user.click(screen.getByRole('button', { name: 'Send' }))
    expect(onSubmit).toHaveBeenCalledWith(12.5)
  })

  it('given an empty amount when submitted then onSubmit is not called', () => {
    const onSubmit = vi.fn<(amount: number) => Promise<void>>()
    open(onSubmit)
    // Submitting the form via its submit event dispatches the FormEvent onto the form, which the
    // submit handler always receives even when the submit button is disabled.
    fireEvent.submit(screen.getByLabelText('How much').closest('form')!)
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('given cancel is clicked then onCancel fires', async () => {
    const { user, onCancel } = open()
    await user.click(screen.getByRole('button', { name: t('offers.form.cancel') }))
    expect(onCancel).toHaveBeenCalled()
  })

  it('given onSubmit rejects then the form stays open', async () => {
    const onSubmit = vi.fn<(amount: number) => Promise<void>>().mockRejectedValue(new Error('boom'))
    const { user } = open(onSubmit)
    await user.type(screen.getByLabelText('How much'), '20')
    await user.click(screen.getByRole('button', { name: 'Send' }))
    // The button re-enables after the rejection.
    expect(screen.getByRole('button', { name: 'Send' })).toBeEnabled()
  })
})
