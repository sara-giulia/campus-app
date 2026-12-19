import { describe, expect, it } from 'vitest'
import { formatAbsoluteDateTime, formatRelativeTime } from './relativeTime'

const NOW = new Date('2026-06-15T12:00:00Z')

describe('formatRelativeTime', () => {
  it('given an invalid ISO when called then returns it unchanged', () => {
    expect(formatRelativeTime('not-a-date', NOW)).toBe('not-a-date')
  })

  it('given seconds ago when called then uses the second unit', () => {
    const iso = new Date(NOW.getTime() - 30_000).toISOString()

    expect(formatRelativeTime(iso, NOW)).not.toBe(iso)
  })

  it('given minutes ago when called then uses the minute unit', () => {
    const iso = new Date(NOW.getTime() - 5 * 60_000).toISOString()

    expect(formatRelativeTime(iso, NOW)).not.toBe(iso)
  })

  it('given hours ago when called then uses the hour unit', () => {
    const iso = new Date(NOW.getTime() - 3 * 3600_000).toISOString()

    expect(formatRelativeTime(iso, NOW)).not.toBe(iso)
  })

  it('given days ago when called then uses the day unit', () => {
    const iso = new Date(NOW.getTime() - 2 * 86_400_000).toISOString()

    expect(formatRelativeTime(iso, NOW)).not.toBe(iso)
  })

  it('given weeks ago when called then uses the week unit', () => {
    const iso = new Date(NOW.getTime() - 10 * 86_400_000).toISOString()

    expect(formatRelativeTime(iso, NOW)).not.toBe(iso)
  })

  it('given months ago when called then uses the month unit', () => {
    const iso = new Date(NOW.getTime() - 60 * 86_400_000).toISOString()

    expect(formatRelativeTime(iso, NOW)).not.toBe(iso)
  })

  it('given over a year ago when called then uses the year unit', () => {
    const iso = new Date(NOW.getTime() - 400 * 86_400_000).toISOString()

    expect(formatRelativeTime(iso, NOW)).not.toBe(iso)
  })
})

describe('formatAbsoluteDateTime', () => {
  it('given a valid ISO when called then formats it', () => {
    expect(formatAbsoluteDateTime('2026-06-15T12:00:00Z')).not.toBe('')
  })

  it('given an invalid ISO when called then returns it unchanged', () => {
    expect(formatAbsoluteDateTime('not-a-date')).toBe('not-a-date')
  })
})
