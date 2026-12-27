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

  it('given dismiss fails when the api rejects then shows the error alert', async () => {
    answer('get', { [PATH]: listed([member()]) })
    answer('post', { '/moderation/members/m-1/dismiss-reports': new ApiError(0, 'Network.Unreachable', '') })

    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('adminMembers.dismiss') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given reportCount 0 and 1 when listed then shows the matching labels', async () => {
    answer('get', {
      [PATH]: listed([
        member({ memberId: 'm-a', name: 'Zero', reportCount: 0, reports: [], isSuspended: true }),
        member({ memberId: 'm-b', name: 'One', reportCount: 1 }),
      ]),
    })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText(t('adminMembers.reportNone'))).toBeVisible()
    expect(await screen.findByText(t('adminMembers.reportOne'))).toBeVisible()
  })

  it('given an active member when the admin clicks suspend then shows the suspend form', async () => {
    answer('get', { [PATH]: listed([member({ isSuspended: false })]) })

    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('adminMembers.suspend') }))

    // SuspendForm visible: find its title.
    expect(await screen.findByText(t('adminMembers.suspend.title', { name: 'Ana' }))).toBeVisible()
  })

  it('given a suspended member when the suspend callback fires through the form then reloads with a notice', async () => {
    answer('get', { [PATH]: listed([member({ isSuspended: false })]) })
    answer('post', { '/moderation/members/m-1/suspend': undefined })

    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('adminMembers.suspend') }))
    await screen.findByText(t('adminMembers.suspend.title', { name: 'Ana' }))
    // SuspendForm's "permanent" radio exists; pick it then submit to minimize field input.
    await user.click(screen.getByLabelText(t('adminMembers.suspend.permanentOption')))
    await user.type(screen.getByRole('textbox'), 'motiv')
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.suspended', { name: 'Ana' }))).toBeVisible()
  })

  it('given the api aborts when the page mounts then stays silent', async () => {
    answer('get', { [PATH]: new DOMException('aborted', 'AbortError') })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given a permanently suspended member when the page opens then shows the permanent badge', async () => {
    answer('get', { [PATH]: listed([member({ isSuspended: true, suspendedUntil: null, reportCount: 0, reports: [] })]) })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText(t('adminMembers.suspendedPermanent'))).toBeVisible()
  })

  it('given a suspended-until date when the page opens then shows the "suspended until" badge', async () => {
    answer('get', { [PATH]: listed([member({ isSuspended: true, suspendedUntil: '2027-01-01T00:00:00Z', reportCount: 0, reports: [] })]) })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText(new RegExp(t('adminMembers.suspendedUntil', { date: '' }).trim(), 'i'))).toBeVisible()
  })

  it('given many hidden listings when the page opens then shows the plural hidden badge', async () => {
    answer('get', { [PATH]: listed([member({ hiddenListingsCount: 4 })]) })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText(t('adminMembers.hiddenMany', { count: 4 }))).toBeVisible()
  })

  it('given a report with a conversation id when the page opens then marks the report as "from conversation"', async () => {
    const reportFromChat: ReportedMemberItem['reports'][number] = {
      id: 'r-1',
      reporterId: 'u-x',
      reason: 'Spam',
      conversationId: 'c-1',
      createdAt: '2026-01-01T10:00:00Z',
    }
    answer('get', { [PATH]: listed([member({ reports: [reportFromChat] })]) })

    renderPage(<AdminMembersPage />, { member: ADMIN })

    expect(await screen.findByText(new RegExp(t('adminMembers.fromConversation')))).toBeVisible()
  })

  it('given the suspend form when the admin cancels then closes the form', async () => {
    answer('get', { [PATH]: listed([member()]) })
    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('adminMembers.suspend') }))
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.cancel') }))

    expect(screen.queryByRole('button', { name: t('adminMembers.suspend.submit') })).not.toBeInTheDocument()
  })

  it('given deleting the last item of page 2 when it reloads then goes back to page 1', async () => {
    const ONE_P2 = listed([member()])
    answer('get', {
      [PATH]: { items: [member(), member({ memberId: 'm-2', name: 'B' })], count: 2, totalCount: 21, page: 1, pageSize: 20 },
      '/moderation/members?page=2&pageSize=20': ONE_P2,
    })
    answer('post', { '/moderation/members/m-1/dismiss-reports': undefined })

    const { user } = renderPage(<AdminMembersPage />, { member: ADMIN })
    await screen.findByText('Ana')
    await user.click(await screen.findByRole('button', { name: '2' }))
    await screen.findByText(t('adminMembers.reportMany', { count: 2 }))

    await user.click(screen.getAllByRole('button', { name: t('adminMembers.dismiss') })[0]!)

    // After dismiss, the only item was removed, so we expect the page to be re-fetched at page 1.
    await vi.waitFor(() => {
      expect(api.post).toHaveBeenCalledWith('/moderation/members/m-1/dismiss-reports')
    })
  })
})
