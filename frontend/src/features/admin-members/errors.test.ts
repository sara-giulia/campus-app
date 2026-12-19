import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { adminMembersErrorMessage, suspendErrorField, SUSPENSION_MAX_DAYS, SUSPENSION_REASON_MAX } from './errors'

describe('adminMembersErrorMessage', () => {
  it.each([
    ['Suspension.ReasonEmpty', t('adminMembers.error.ReasonEmpty')],
    ['Suspension.ReasonTooLong', t('adminMembers.error.ReasonTooLong', { max: SUSPENSION_REASON_MAX })],
    ['Suspension.UntilInPast', t('adminMembers.error.UntilInPast')],
    ['Suspension.TooLong', t('adminMembers.error.TooLong', { days: SUSPENSION_MAX_DAYS })],
    ['Suspension.Self', t('adminMembers.error.Self')],
    ['Member.CannotSuspendAdmin', t('adminMembers.error.CannotSuspendAdmin')],
    ['Member.AlreadySuspended', t('adminMembers.error.AlreadySuspended')],
    ['Member.NotSuspended', t('adminMembers.error.NotSuspended')],
    ['Member.NotFound', t('adminMembers.error.MemberNotFound')],
    ['Report.NoPendingReports', t('adminMembers.error.NoPendingReports')],
    ['Moderation.InvalidPage', t('adminMembers.error.InvalidPage')],
    ['Moderation.InvalidPageSize', t('adminMembers.error.InvalidPage')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(adminMembersErrorMessage(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown ApiError code when mapped then falls back to the shared errorMessage', () => {
    expect(adminMembersErrorMessage(new ApiError(500, 'Server.Oops', 'broken'))).toBe('broken')
  })

  it('given a non-ApiError when mapped then falls back to the shared errorMessage', () => {
    expect(adminMembersErrorMessage(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})

describe('suspendErrorField', () => {
  it('given Suspension.ReasonEmpty when placed then returns the reason field', () => {
    expect(suspendErrorField(new ApiError(400, 'Suspension.ReasonEmpty', ''))).toBe('reason')
  })

  it('given Suspension.ReasonTooLong when placed then returns the reason field', () => {
    expect(suspendErrorField(new ApiError(400, 'Suspension.ReasonTooLong', ''))).toBe('reason')
  })

  it('given Suspension.UntilInPast when placed then returns the until field', () => {
    expect(suspendErrorField(new ApiError(400, 'Suspension.UntilInPast', ''))).toBe('until')
  })

  it('given Suspension.TooLong when placed then returns the until field', () => {
    expect(suspendErrorField(new ApiError(400, 'Suspension.TooLong', ''))).toBe('until')
  })

  it('given an unrelated code when placed then returns null', () => {
    expect(suspendErrorField(new ApiError(500, 'Other', ''))).toBeNull()
  })

  it('given a non-ApiError when placed then returns null', () => {
    expect(suspendErrorField(new Error('boom'))).toBeNull()
  })
})
