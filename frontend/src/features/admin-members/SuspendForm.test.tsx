import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { SuspendForm } from './SuspendForm'
import type { ReportedMemberItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function member(): ReportedMemberItem {
  return {
    memberId: 'm-1',
    name: 'Ana',
    email: 'ana@test.ro',
    reportCount: 2,
    lastReportedAt: '2026-01-01T10:00:00Z',
    hiddenListingsCount: 0,
    isSuspended: false,
    suspendedUntil: null,
    reports: [],
  }
}

function open() {
  const onDone = vi.fn()
  const onCancel = vi.fn()
  return { onDone, onCancel, ...renderPage(<SuspendForm member={member()} onDone={onDone} onCancel={onCancel} />) }
}

describe('SuspendForm', () => {
  let confirmSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true)
  })

  afterEach(() => {
    confirmSpy.mockRestore()
  })

  it('when rendered then shows the reason textarea and the submit button', () => {
    open()

    expect(screen.getByLabelText(t('adminMembers.suspend.reason'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('adminMembers.suspend.submit') })).toBeVisible()
  })

  it('given no reason when the user submits then shows the reason empty error', async () => {
    const { user } = open()

    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.error.ReasonEmpty'))).toBeVisible()
  })

  it('given permanent and a reason when the user submits then calls the api with until null', async () => {
    answer('post', { '/moderation/members/m-1/suspend': undefined })
    const { user, onDone } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    await user.click(screen.getByLabelText(t('adminMembers.suspend.permanentOption')))
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(api.post).toHaveBeenCalledWith('/moderation/members/m-1/suspend', { reason: 'spam', until: null })
    await vi.waitFor(() => expect(onDone).toHaveBeenCalled())
  })

  it('when the user cancels then onCancel is called', async () => {
    const { user, onCancel } = open()

    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.cancel') }))

    expect(onCancel).toHaveBeenCalled()
  })

  it('given the admin says no to the confirm when submitting then does not call the api', async () => {
    confirmSpy.mockReturnValue(false)
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    await user.click(screen.getByLabelText(t('adminMembers.suspend.permanentOption')))
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(api.post).not.toHaveBeenCalled()
  })

  it('given a server reason error when submitted then shows it on the reason field', async () => {
    answer('post', { '/moderation/members/m-1/suspend': new ApiError(400, 'Suspension.ReasonTooLong', '') })
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'x')
    await user.click(screen.getByLabelText(t('adminMembers.suspend.permanentOption')))
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.error.ReasonTooLong', { max: 500 }))).toBeVisible()
  })

  it('given a plain server error when submitted then shows it on the form alert', async () => {
    answer('post', { '/moderation/members/m-1/suspend': new ApiError(500, 'Server.Oops', 'broken') })
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    await user.click(screen.getByLabelText(t('adminMembers.suspend.permanentOption')))
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText('broken')).toBeVisible()
  })
})
