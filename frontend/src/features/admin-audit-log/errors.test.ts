import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { auditLogError } from './errors'

describe('auditLogError', () => {
  it.each([
    ['Http.401', t('auditLog.error.Http.401')],
    ['Http.403', t('auditLog.error.Http.403')],
    ['AuditLog.InvalidPage', t('auditLog.error.InvalidPage')],
    ['AuditLog.InvalidPageSize', t('auditLog.error.InvalidPage')],
    ['AuditLog.InvalidAction', t('auditLog.error.InvalidFilter')],
    ['AuditLog.InvalidTargetType', t('auditLog.error.InvalidFilter')],
    ['AuditLog.InvalidRange', t('auditLog.error.InvalidRange')],
    ['Network.Unreachable', t('common.networkUnreachable')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(auditLogError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown ApiError code when mapped then falls back to the shared errorMessage', () => {
    expect(auditLogError(new ApiError(500, 'Unknown', 'ceva nu a mers'))).toBe('ceva nu a mers')
  })

  it('given a non-ApiError when mapped then falls back to the shared errorMessage', () => {
    expect(auditLogError(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})
