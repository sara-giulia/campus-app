import { screen, fireEvent } from '@testing-library/react'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { renderPage } from '../../test/render'
import { ConfirmDialog } from './ConfirmDialog'

// jsdom does not implement HTMLDialogElement.showModal/close; stub them so the effect body runs.
beforeEach(() => {
  HTMLDialogElement.prototype.showModal = function () {
    this.setAttribute('open', '')
  }
  HTMLDialogElement.prototype.close = function () {
    this.removeAttribute('open')
  }
})

describe('ConfirmDialog', () => {
  it('given the dialog is open when the user clicks confirm then calls onConfirm', async () => {
    const onConfirm = vi.fn()
    const { user } = renderPage(<ConfirmDialog message="Sure?" confirmText="Yes" cancelText="No" onConfirm={onConfirm} onCancel={vi.fn()} />)
    await user.click(screen.getByRole('button', { name: 'Yes' }))
    expect(onConfirm).toHaveBeenCalled()
  })

  it('given the dialog is open when the user clicks cancel then calls onCancel', async () => {
    const onCancel = vi.fn()
    const { user } = renderPage(<ConfirmDialog message="Sure?" confirmText="Yes" cancelText="No" onConfirm={vi.fn()} onCancel={onCancel} />)
    await user.click(screen.getByRole('button', { name: 'No' }))
    expect(onCancel).toHaveBeenCalled()
  })

  it('given the user presses Escape when not busy then onCancel fires', () => {
    const onCancel = vi.fn()
    renderPage(<ConfirmDialog message="X" confirmText="Y" cancelText="N" onConfirm={vi.fn()} onCancel={onCancel} />)
    const dialog = document.querySelector('dialog')!
    fireEvent(dialog, new Event('cancel', { cancelable: true, bubbles: false }))
    expect(onCancel).toHaveBeenCalled()
  })

  it('given busy when the user presses Escape then onCancel does not fire', () => {
    const onCancel = vi.fn()
    renderPage(<ConfirmDialog message="X" confirmText="Y" cancelText="N" busy onConfirm={vi.fn()} onCancel={onCancel} />)
    const dialog = document.querySelector('dialog')!
    fireEvent(dialog, new Event('cancel', { cancelable: true, bubbles: false }))
    expect(onCancel).not.toHaveBeenCalled()
  })

  it('given busy when rendered then disables the cancel button', () => {
    renderPage(<ConfirmDialog message="X" confirmText="Y" cancelText="N" busy onConfirm={vi.fn()} onCancel={vi.fn()} />)
    expect(screen.getByRole('button', { name: 'N' })).toBeDisabled()
  })

  it('given a click inside the dialog when it fires then it does not reach the page behind', async () => {
    const onPageClick = vi.fn()
    const { user } = renderPage(
      // eslint-disable-next-line jsx-a11y/no-static-element-interactions
      <div onClick={onPageClick}>
        <ConfirmDialog message="X" confirmText="Y" cancelText="N" onConfirm={vi.fn()} onCancel={vi.fn()} />
      </div>,
    )
    await user.click(screen.getByText('X'))
    expect(onPageClick).not.toHaveBeenCalled()
  })

  it('given an error when rendered then shows it', () => {
    renderPage(<ConfirmDialog message="X" confirmText="Y" cancelText="N" error={<span>boom</span>} onConfirm={vi.fn()} onCancel={vi.fn()} />)
    expect(screen.getByText('boom')).toBeVisible()
  })
})
