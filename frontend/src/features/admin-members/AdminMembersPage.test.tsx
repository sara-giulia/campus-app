import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { AdminMembersPage } from './AdminMembersPage'
import type { ReportedMemberItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const PATH = '/moderation/members?page=1&pageSize=20'

function member(overrides: Partial<ReportedMemberItem> = {}): ReportedMemberItem {
  return {
    memberId: 'm-1',
    name: 'Ana',
    email: 'ana@test.ro',
    reportCount: 2,
    lastReportedAt: '2026-01-01T10:00:00Z',
    hiddenListingsCount: 1,
    isSuspended: false,
    suspendedUntil: null,
    reports: [{ id: 'r-1', reporterId: 'u-x', reason: 'Spam', conversationId: null, createdAt: '2026-01-01T10:00:00Z' }],
    ...overrides,
  }
}

function listed(items: ReportedMemberItem[]) {
  return { items, count: items.length, totalCount: items.length, page: 1, pageSize: 20 }
}

describe('AdminMembersPage', () => {
  let confirmSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true)
  })

  afterEach(() => {
    confirmSpy.mockRestore()
  })

  it('given no reports when the page opens then shows the empty state', async () => {
    answer('get', { [PATH]: listed([]) })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText(t('adminMembers.emptyTitle'))).toBeVisible()
  })

  it('given a reported member when the page opens then shows the name and the email', async () => {
    answer('get', { [PATH]: listed([member()]) })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText('Ana')).toBeVisible()
    expect(screen.getByText(/ana@test\.ro/)).toBeVisible()
  })

  it('given a reported member when the admin dismisses then calls the api', async () => {
    answer('get', { [PATH]: listed([member()]) })
    answer('post', { '/moderation/members/m-1/dismiss-reports': undefined })

    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('adminMembers.dismiss') }))

    await vi.waitFor(() => {
      expect(api.post).toHaveBeenCalledWith('/moderation/members/m-1/dismiss-reports')
    })
  })

  it('given a suspended member when the admin lifts then calls the api', async () => {
    answer('get', { [PATH]: listed([member({ isSuspended: true, suspendedUntil: null })]) })
    answer('post', { '/moderation/members/m-1/lift-suspension': undefined })

    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('adminMembers.lift') }))

    await vi.waitFor(() => {
      expect(api.post).toHaveBeenCalledWith('/moderation/members/m-1/lift-suspension')
    })
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { [PATH]: new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given the admin says no when dismissing then does not call the api', async () => {
    confirmSpy.mockReturnValue(false)
    answer('get', { [PATH]: listed([member()]) })

    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('adminMembers.dismiss') }))

    expect(api.post).not.toHaveBeenCalled()
  })
})
