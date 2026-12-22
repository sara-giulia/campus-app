import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { answer, api } from '../../test/apiClient'
import { ADMIN, STUDENT, renderPage, t } from '../../test/render'
import { BlockButton } from './BlockButton'

vi.mock('../../api/client', () => import('../../test/apiClient'))

beforeEach(() => {
  HTMLDialogElement.prototype.showModal = function () {
    this.open = true
  }
  HTMLDialogElement.prototype.close = function () {
    this.open = false
  }
})

describe('BlockButton', () => {
  it('given no logged-in user when rendered then renders nothing', () => {
    const { container } = renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: null })

    expect(container).toBeEmptyDOMElement()
  })

  it('given an admin viewing another member when rendered then renders nothing', () => {
    const { container } = renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: ADMIN })

    expect(container).toBeEmptyDOMElement()
  })

  it('given the user looking at themselves when rendered then renders nothing', () => {
    const { container } = renderPage(<BlockButton memberId={STUDENT.id} name="Me" />, { member: STUDENT })

    expect(container).toBeEmptyDOMElement()
  })

  it('given the member is not blocked yet when rendered then shows the Block button', async () => {
    answer('get', { '/members/me/blocked': { items: [] } })

    renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })

    const button = await screen.findByRole('button', { name: t('blocks.block') })
    await waitFor(() => expect(button).toBeEnabled())
  })

  it('given the member is already blocked when rendered then shows the Unblock button', async () => {
    answer('get', { '/members/me/blocked': { items: [{ memberId: 'u-2', name: 'Ana' }] } })

    renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })

    expect(await screen.findByRole('button', { name: t('blocks.unblock') })).toBeEnabled()
  })

  it('given the member is not blocked when the user clicks Block then opens the confirm dialog', async () => {
    answer('get', { '/members/me/blocked': { items: [] } })

    const { user } = renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(await screen.findByRole('button', { name: t('blocks.block') }))

    expect(screen.getByText(t('blocks.confirm', { name: 'Ana' }))).toBeInTheDocument()
  })

  it('given the dialog is open when the user confirms then calls POST', async () => {
    answer('get', { '/members/me/blocked': { items: [] } })
    vi.mocked(api.post).mockResolvedValue(undefined)

    const { user } = renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(await screen.findByRole('button', { name: t('blocks.block') }))
    await user.click(screen.getByRole('button', { name: t('blocks.confirmYes') }))

    await waitFor(() => expect(api.post).toHaveBeenCalledWith('/members/u-2/block'))
  })

  it('given the dialog is open when the user cancels then closes the dialog', async () => {
    answer('get', { '/members/me/blocked': { items: [] } })

    const { user } = renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(await screen.findByRole('button', { name: t('blocks.block') }))
    await user.click(screen.getByRole('button', { name: t('confirmDialog.cancel') }))

    expect(screen.queryByText(t('blocks.confirm', { name: 'Ana' }))).not.toBeInTheDocument()
  })

  it('given the member is blocked when the user clicks Unblock then DELETEs without a dialog', async () => {
    answer('get', { '/members/me/blocked': { items: [{ memberId: 'u-2', name: 'Ana' }] } })
    vi.mocked(api.delete).mockResolvedValue(undefined)

    const { user } = renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(await screen.findByRole('button', { name: t('blocks.unblock') }))

    await waitFor(() => expect(api.delete).toHaveBeenCalledWith('/members/u-2/block'))
  })

  it('given the block call fails when confirmed then shows an alert in the dialog', async () => {
    answer('get', { '/members/me/blocked': { items: [] } })
    vi.mocked(api.post).mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))

    const { user } = renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(await screen.findByRole('button', { name: t('blocks.block') }))
    await user.click(screen.getByRole('button', { name: t('blocks.confirmYes') }))

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given the blocked list api aborts when the button mounts then stays silent', async () => {
    answer('get', { '/members/me/blocked': new DOMException('aborted', 'AbortError') })

    renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given the blocked list load fails when the button mounts then shows an error alert outside the dialog', async () => {
    answer('get', { '/members/me/blocked': new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<BlockButton memberId="u-2" name="Ana" />, { member: STUDENT })

    expect(await screen.findByRole('alert')).toBeVisible()
  })
})
