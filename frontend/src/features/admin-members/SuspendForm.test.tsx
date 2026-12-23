import { fireEvent, screen } from '@testing-library/react'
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

  it('given a reason that is too long when the user submits then shows the too-long error', async () => {
    const { user } = open()

    const longReason = 'x'.repeat(501)
    const textarea = screen.getByLabelText(t('adminMembers.suspend.reason')) as HTMLTextAreaElement
    // The textarea has maxLength=500 which blocks user.type past 500; set the value directly so the
    // validation branch "trimmed.length > SUSPENSION_REASON_MAX" runs.
    textarea.removeAttribute('maxLength')
    await user.type(textarea, longReason)
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.error.ReasonTooLong', { max: 500 }))).toBeVisible()
  })

  it('given an empty until date when the user submits a non-permanent suspend then shows the untilRequired error', async () => {
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    const until = screen.getByLabelText(t('adminMembers.suspend.until')) as HTMLInputElement
    fireEvent.change(until, { target: { value: '' } })
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.suspend.untilRequired'))).toBeVisible()
  })

  it('given an until date in the past when the user submits then shows the UntilInPast error', async () => {
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    const until = screen.getByLabelText(t('adminMembers.suspend.until')) as HTMLInputElement
    // Remove the min attribute that would otherwise block the past value, so we can hit the past branch.
    until.removeAttribute('min')
    fireEvent.change(until, { target: { value: '2000-01-01T12:00' } })
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.error.UntilInPast'))).toBeVisible()
  })

  it('given an until date too far in the future when the user submits then shows the TooLong error', async () => {
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    const until = screen.getByLabelText(t('adminMembers.suspend.until')) as HTMLInputElement
    until.removeAttribute('max')
    // SUSPENSION_MAX_DAYS is 365. Pick a date 2 years in the future (from "now").
    const far = new Date(Date.now() + 365 * 2 * 24 * 60 * 60 * 1000)
    fireEvent.change(until, { target: { value: `${far.toISOString().slice(0, 10)}T12:00` } })
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.error.TooLong', { days: 365 }))).toBeVisible()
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

  it('given a valid non-permanent suspend when submitted then calls the api with an until ISO string', async () => {
    answer('post', { '/moderation/members/m-1/suspend': undefined })
    const { user, onDone } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    await vi.waitFor(() => expect(api.post).toHaveBeenCalled())
    const [, body] = vi.mocked(api.post).mock.calls[0]!
    expect((body as { until: string }).until).toMatch(/\d{4}-\d{2}-\d{2}T/)
    await vi.waitFor(() => expect(onDone).toHaveBeenCalled())
  })

  it('given a server until-field error when submitted then shows it on the until field', async () => {
    answer('post', { '/moderation/members/m-1/suspend': new ApiError(400, 'Suspension.UntilInPast', '') })
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    expect(await screen.findByText(t('adminMembers.error.UntilInPast'))).toBeVisible()
  })

  it('given the user flips from permanent back to a date when submitted then uses the date', async () => {
    answer('post', { '/moderation/members/m-1/suspend': undefined })
    const { user } = open()

    await user.type(screen.getByLabelText(t('adminMembers.suspend.reason')), 'spam')
    await user.click(screen.getByLabelText(t('adminMembers.suspend.permanentOption')))
    // Switch back to the "until" radio: fires the setPermanent(false) handler.
    await user.click(screen.getByLabelText(t('adminMembers.suspend.untilOption')))
    await user.click(screen.getByRole('button', { name: t('adminMembers.suspend.submit') }))

    await vi.waitFor(() => expect(api.post).toHaveBeenCalled())
  })
})
