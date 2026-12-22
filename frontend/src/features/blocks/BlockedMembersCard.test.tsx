import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { answer, api } from '../../test/apiClient'
import { STUDENT, renderPage, t } from '../../test/render'
import { BlockedMembersCard } from './BlockedMembersCard'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('BlockedMembersCard', () => {
  it('given no items when the card loads then shows the empty state', async () => {
    answer('get', { '/members/me/blocked': { items: [] } })

    renderPage(<BlockedMembersCard />, { member: STUDENT })

    expect(await screen.findByText(t('blocks.emptyTitle'))).toBeInTheDocument()
  })

  it('given one blocked member when the card loads then shows the name and an unblock button', async () => {
    answer('get', { '/members/me/blocked': { items: [{ memberId: 'u-2', name: 'Ana' }] } })

    renderPage(<BlockedMembersCard />, { member: STUDENT })

    expect(await screen.findByRole('link', { name: 'Ana' })).toHaveAttribute('href', '/members/u-2')
    expect(screen.getByRole('button', { name: t('blocks.unblock') })).toBeEnabled()
  })

  it('given the unblock button when clicked then DELETEs and removes the row', async () => {
    answer('get', { '/members/me/blocked': { items: [{ memberId: 'u-2', name: 'Ana' }] } })
    vi.mocked(api.delete).mockResolvedValue(undefined)

    const { user } = renderPage(<BlockedMembersCard />, { member: STUDENT })
    await screen.findByRole('link', { name: 'Ana' })
    await user.click(screen.getByRole('button', { name: t('blocks.unblock') }))

    await waitFor(() => expect(api.delete).toHaveBeenCalledWith('/members/u-2/block'))
    await waitFor(() => expect(screen.queryByRole('link', { name: 'Ana' })).not.toBeInTheDocument())
  })

  it('given the api fails on load when the card renders then shows an error alert', async () => {
    answer('get', { '/members/me/blocked': new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<BlockedMembersCard />, { member: STUDENT })

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given the api aborts the blocked list when the card mounts then stays silent', async () => {
    answer('get', { '/members/me/blocked': new DOMException('aborted', 'AbortError') })

    renderPage(<BlockedMembersCard />, { member: STUDENT })

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given the api fails on unblock then shows an error alert and keeps the row', async () => {
    answer('get', { '/members/me/blocked': { items: [{ memberId: 'u-2', name: 'Ana' }] } })
    vi.mocked(api.delete).mockRejectedValue(new ApiError(0, 'Network.Unreachable', ''))

    const { user } = renderPage(<BlockedMembersCard />, { member: STUDENT })
    await screen.findByRole('link', { name: 'Ana' })
    await user.click(screen.getByRole('button', { name: t('blocks.unblock') }))

    expect(await screen.findByRole('alert')).toBeVisible()
    expect(screen.getByRole('link', { name: 'Ana' })).toBeInTheDocument()
  })
})
