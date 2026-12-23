import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { api } from '../../test/apiClient'
import { STUDENT, renderPage, t } from '../../test/render'
import { ReportMemberButton } from './ReportMemberButton'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('ReportMemberButton', () => {
  it('given no logged-in user when rendered then renders nothing', () => {
    const { container } = renderPage(<ReportMemberButton memberId="u-2" name="Ana" />, { member: null })

    expect(container).toBeEmptyDOMElement()
  })

  it('given the user looking at themselves when rendered then renders nothing', () => {
    const { container } = renderPage(<ReportMemberButton memberId={STUDENT.id} name="Me" />, { member: STUDENT })

    expect(container).toBeEmptyDOMElement()
  })

  it('given a different member when rendered then shows the open link', () => {
    renderPage(<ReportMemberButton memberId="u-2" name="Ana" />, { member: STUDENT })

    expect(screen.getByRole('button', { name: t('memberReports.open') })).toBeInTheDocument()
  })

  it('given the button is clicked when opened then shows the textarea', async () => {
    const { user } = renderPage(<ReportMemberButton memberId="u-2" name="Ana" />, { member: STUDENT })

    await user.click(screen.getByRole('button', { name: t('memberReports.open') }))

    expect(screen.getByLabelText(t('memberReports.why', { name: 'Ana' }))).toBeInTheDocument()
  })

  it('given the form is open when the user submits with a reason then calls POST and shows the thanks alert', async () => {
    vi.mocked(api.post).mockResolvedValue({ id: 'r-1', reportedMemberId: 'u-2', createdAt: '2026-01-01T00:00:00Z' })

    const { user } = renderPage(<ReportMemberButton memberId="u-2" name="Ana" conversationId="c-1" />, { member: STUDENT })
    await user.click(screen.getByRole('button', { name: t('memberReports.open') }))
    await user.type(screen.getByLabelText(t('memberReports.why', { name: 'Ana' })), 'Spam')
    await user.click(screen.getByRole('button', { name: t('memberReports.send') }))

    await waitFor(() => expect(api.post).toHaveBeenCalledWith('/members/u-2/reports', { reason: 'Spam', conversationId: 'c-1' }))
    expect(screen.getByText(t('memberReports.thanks'))).toBeInTheDocument()
  })

  it('given the api rejects when sending then shows the error', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'MemberReport.AlreadyExists', ''))

    const { user } = renderPage(<ReportMemberButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(screen.getByRole('button', { name: t('memberReports.open') }))
    await user.type(screen.getByLabelText(t('memberReports.why', { name: 'Ana' })), 'Spam')
    await user.click(screen.getByRole('button', { name: t('memberReports.send') }))

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given the user clicks cancel when the form is open then closes the form', async () => {
    const { user } = renderPage(<ReportMemberButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(screen.getByRole('button', { name: t('memberReports.open') }))
    await user.click(screen.getByRole('button', { name: t('memberReports.cancel') }))

    expect(screen.queryByLabelText(t('memberReports.why', { name: 'Ana' }))).not.toBeInTheDocument()
  })

  it('given an empty reason when send is pressed then does not call the API', async () => {
    const { user } = renderPage(<ReportMemberButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(screen.getByRole('button', { name: t('memberReports.open') }))

    const send = screen.getByRole('button', { name: t('memberReports.send') })
    expect(send).toBeDisabled()
    expect(api.post).not.toHaveBeenCalled()
  })

  it('given only whitespace in the reason when the form submits directly then shows the empty-reason error', async () => {
    const { fireEvent } = await import('@testing-library/react')
    const { user } = renderPage(<ReportMemberButton memberId="u-2" name="Ana" />, { member: STUDENT })
    await user.click(screen.getByRole('button', { name: t('memberReports.open') }))

    const textarea = screen.getByLabelText(t('memberReports.why', { name: 'Ana' }))
    fireEvent.change(textarea, { target: { value: '   ' } })
    // Submit via the form element: the Button is disabled while reason is empty, so fireEvent.submit
    // is the only way to reach the guard.
    const form = textarea.closest('form')!
    fireEvent.submit(form)

    expect(await screen.findByText(t('memberReports.error.ReasonEmpty'))).toBeVisible()
    expect(api.post).not.toHaveBeenCalled()
  })
})
