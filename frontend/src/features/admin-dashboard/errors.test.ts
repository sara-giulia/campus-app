import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { dashboardError } from './errors'

describe('dashboardError', () => {
  it.each([
    ['Http.401', t('dashboard.error.Http.401')],
    ['Http.403', t('dashboard.error.Http.403')],
    ['Dashboard.InvalidPeriod', t('dashboard.error.InvalidPeriod')],
    ['Network.Unreachable', t('common.networkUnreachable')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(dashboardError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown ApiError code when mapped then falls back to the shared errorMessage', () => {
    expect(dashboardError(new ApiError(500, 'Unknown', 'oops'))).toBe('oops')
  })

  it('given a non-ApiError when mapped then falls back to the shared errorMessage', () => {
    expect(dashboardError(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})
