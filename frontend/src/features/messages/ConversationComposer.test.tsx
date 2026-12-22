import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ConversationComposer } from './ConversationComposer'

function render(overrides: Partial<Parameters<typeof ConversationComposer>[0]> = {}) {
  const props = {
    isBuyer: false,
    offerBlocked: null,
    sending: false,
    sendError: null,
    offerError: null,
    onSend: vi.fn().mockResolvedValue(undefined),
    onMakeOffer: vi.fn().mockResolvedValue(undefined),
    onClearOfferError: vi.fn(),
    ...overrides,
  }
  return { ...renderPage(<ConversationComposer {...props} />), props }
}

describe('ConversationComposer', () => {
  it('given a seller when rendered then does not show the offer button', () => {
    render({ isBuyer: false })

    expect(screen.queryByRole('button', { name: t('offers.panel.make') })).not.toBeInTheDocument()
  })

  it('given a buyer with no offer block when rendered then shows the offer button', () => {
    render({ isBuyer: true })

    expect(screen.getByRole('button', { name: t('offers.panel.make') })).toBeEnabled()
  })

  it('given a buyer and a blocked offer when rendered then disables the offer button and shows the reason', () => {
    render({ isBuyer: true, offerBlocked: 'Pending offer' })

    const button = screen.getByRole('button', { name: t('offers.panel.make') })
    expect(button).toBeDisabled()
    expect(screen.getByText('Pending offer')).toBeInTheDocument()
  })

  it('given the buyer when they click the make-offer button then shows the amount form', async () => {
    const { user } = render({ isBuyer: true })

    await user.click(screen.getByRole('button', { name: t('offers.panel.make') }))

    expect(screen.getByLabelText(t('offers.panel.howMuch'))).toBeInTheDocument()
  })

  it('given the buyer opened and then clicked the button again when toggled then hides the amount form', async () => {
    const { user } = render({ isBuyer: true })

    const btn = screen.getByRole('button', { name: t('offers.panel.make') })
    await user.click(btn)
    await user.click(btn)

    expect(screen.queryByLabelText(t('offers.panel.howMuch'))).not.toBeInTheDocument()
  })

  it('given typed text when submitted then calls onSend and clears the textarea', async () => {
    const { user, props } = render()

    const area = screen.getByPlaceholderText(t('messages.placeholder'))
    await user.type(area, 'Salut')
    await user.click(screen.getByRole('button', { name: t('messages.send') }))

    expect(props.onSend).toHaveBeenCalledWith('Salut')
    expect(area).toHaveValue('')
  })

  it('given empty text when rendered then disables the send button', () => {
    render()

    expect(screen.getByRole('button', { name: t('messages.send') })).toBeDisabled()
  })

  it('given typed text when Enter is pressed (no shift) then submits the form', async () => {
    const { user, props } = render()

    const area = screen.getByPlaceholderText(t('messages.placeholder'))
    await user.type(area, 'Salut{Enter}')

    expect(props.onSend).toHaveBeenCalledWith('Salut')
  })

  it('given typed text when Shift+Enter is pressed then adds a newline and does not submit', async () => {
    const { user, props } = render()

    const area = screen.getByPlaceholderText(t('messages.placeholder')) as HTMLTextAreaElement
    await user.type(area, 'Line1{Shift>}{Enter}{/Shift}Line2')

    expect(area.value).toContain('\n')
    expect(props.onSend).not.toHaveBeenCalled()
  })

  it('given sendError when rendered then shows an alert', () => {
    render({ sendError: 'Nope' })

    expect(screen.getByRole('alert')).toHaveTextContent('Nope')
  })

  it('given offerError when rendered then shows an alert', () => {
    render({ offerError: 'Offer too low' })

    expect(screen.getByRole('alert')).toHaveTextContent('Offer too low')
  })

  it('given the amount form when submitted with a value then calls onMakeOffer', async () => {
    const onMakeOffer = vi.fn().mockResolvedValue(undefined)
    const { user } = render({ isBuyer: true, onMakeOffer })

    await user.click(screen.getByRole('button', { name: t('offers.panel.make') }))
    const amount = screen.getByLabelText(t('offers.panel.howMuch'))
    await user.type(amount, '90')
    await user.click(screen.getByRole('button', { name: t('offers.panel.submit') }))

    expect(onMakeOffer).toHaveBeenCalled()
  })

  it('given opening the make-offer form when clicked then clears the previous offer error', async () => {
    const onClearOfferError = vi.fn()
    const { user } = render({ isBuyer: true, onClearOfferError })

    await user.click(screen.getByRole('button', { name: t('offers.panel.make') }))

    expect(onClearOfferError).toHaveBeenCalled()
  })

  it('given the amount form open when the buyer cancels then the form hides again', async () => {
    const { user } = render({ isBuyer: true })

    await user.click(screen.getByRole('button', { name: t('offers.panel.make') }))
    // OfferAmountForm shows a cancel button.
    await user.click(screen.getByRole('button', { name: t('offers.form.cancel') }))

    expect(screen.queryByLabelText(t('offers.panel.howMuch'))).not.toBeInTheDocument()
  })
})
