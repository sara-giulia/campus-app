import { describe, expect, it } from 'vitest'
import { DEFAULT_PERIOD, HEALTH_LABELS, HEALTH_TONES, PERIOD_LABELS, PERIODS } from './types'

describe('dashboard types', () => {
  it('given PERIODS when read then contains today 7d and 30d', () => {
    expect(PERIODS).toEqual(['today', '7d', '30d'])
  })

  it('given DEFAULT_PERIOD when read then is 7d', () => {
    expect(DEFAULT_PERIOD).toBe('7d')
  })

  it.each(['today', '7d', '30d'] as const)('given PERIOD_LABELS and %s when read then maps to a translation key', (period) => {
    expect(PERIOD_LABELS[period]).toMatch(/^dashboard\.period\./)
  })

  it.each(['Healthy', 'Degraded', 'Unhealthy'] as const)('given HEALTH_LABELS and %s when read then maps to a translation key', (status) => {
    expect(HEALTH_LABELS[status]).toMatch(/^dashboard\.health\./)
  })

  it.each([
    ['Healthy', 'success'],
    ['Degraded', 'warning'],
    ['Unhealthy', 'danger'],
  ] as const)('given HEALTH_TONES and %s when read then maps to %s', (status, tone) => {
    expect(HEALTH_TONES[status]).toBe(tone)
  })
})
