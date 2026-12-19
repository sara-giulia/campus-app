import { describe, expect, it } from 'vitest'
import { applyLanguage } from '../../i18n/store'
import type { EndpointMetric } from './metricsResponse'
import { errorRate, formatMs, formatRate, HIGH_ERROR_RATE, isOptionsRoute } from './metricsFormat'

function row(overrides: Partial<EndpointMetric> = {}): EndpointMetric {
  return {
    route: 'GET /api/v1/listings',
    requests: 10,
    errors: 1,
    p50Ms: 20,
    p95Ms: 40,
    ...overrides,
  } as EndpointMetric
}

describe('metricsFormat', () => {
  it('given HIGH_ERROR_RATE when read then is 0.05', () => {
    expect(HIGH_ERROR_RATE).toBe(0.05)
  })

  it('given an OPTIONS route when checked then returns true', () => {
    expect(isOptionsRoute('OPTIONS /api/v1/listings')).toBe(true)
    expect(isOptionsRoute('options /api/v1/listings')).toBe(true)
  })

  it('given a non-OPTIONS route when checked then returns false', () => {
    expect(isOptionsRoute('GET /api/v1/listings')).toBe(false)
  })

  it('given a row with requests when the error rate is computed then returns errors over requests', () => {
    expect(errorRate(row({ requests: 100, errors: 5 }))).toBeCloseTo(0.05)
  })

  it('given a row with no requests when the error rate is computed then returns zero', () => {
    expect(errorRate(row({ requests: 0, errors: 0 }))).toBe(0)
  })

  it('given null when ms is formatted then returns the em dash placeholder', () => {
    expect(formatMs(null)).toBe('—')
  })

  it('given a number when ms is formatted then shows one decimal and the ms suffix', () => {
    applyLanguage('en')
    expect(formatMs(12.345)).toBe('12.3 ms')
  })

  it('given a rate when formatted then returns a percentage with one decimal', () => {
    applyLanguage('en')
    expect(formatRate(0.123)).toBe('12.3%')
  })
})
