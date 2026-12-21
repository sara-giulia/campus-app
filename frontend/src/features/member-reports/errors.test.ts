import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { REPORT_REASON_MAX, reportMemberErrorMessage } from './errors'

describe('reportMemberErrorMessage', () => {
  it('given a non-ApiError when called then returns the shared errorMessage', () => {
    expect(reportMemberErrorMessage(new Error('boom'))).toBeTruthy()
  })

  it.each([['MemberReport.ReasonEmpty'], ['MemberReport.Self'], ['MemberReport.ConversationInvalid'], ['MemberReport.AlreadyExists'], ['Member.NotFound']])(
    'given %s when called then returns a translated message',
    (code) => {
      const result = reportMemberErrorMessage(new ApiError(400, code, ''))
      expect(result).toBeTruthy()
      expect(result).not.toBe(code)
    },
  )

  it('given ReasonTooLong when called then uses the max constant in the message', () => {
    const result = reportMemberErrorMessage(new ApiError(400, 'MemberReport.ReasonTooLong', ''))
    expect(result).toContain(String(REPORT_REASON_MAX))
  })

  it('given an unknown ApiError code when called then falls back to the shared errorMessage', () => {
    expect(reportMemberErrorMessage(new ApiError(0, 'Network.Unreachable', ''))).toBeTruthy()
  })
})
