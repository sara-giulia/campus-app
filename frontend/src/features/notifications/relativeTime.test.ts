import { describe, expect, it } from 'vitest'
import { formatAbsoluteDateTime, formatRelativeTime } from './relativeTime'

const NOW = new Date('2026-06-01T12:00:00Z')

function ago(seconds: number): string {
  return new Date(NOW.getTime() - seconds * 1000).toISOString()
}

describe('relativeTime', () => {
  describe('formatRelativeTime', () => {
    it('given a few seconds ago when formatted then uses the "second" unit', () => {
      expect(formatRelativeTime(ago(10), NOW)).toMatch(/secund|second/i)
    })

    it('given a few minutes ago when formatted then uses the "minute" unit', () => {
      expect(formatRelativeTime(ago(120), NOW)).toMatch(/minut/i)
    })

    it('given a few hours ago when formatted then uses the "hour" unit', () => {
      expect(formatRelativeTime(ago(2 * 3600), NOW)).toMatch(/or[aăe]|hour/i)
    })

    it('given a few days ago when formatted then uses the "day" unit', () => {
      expect(formatRelativeTime(ago(4 * 86400), NOW)).toMatch(/zi|day/i)
    })

    it('given a few weeks ago when formatted then uses the "week" unit', () => {
      expect(formatRelativeTime(ago(14 * 86400), NOW)).toMatch(/săpt|week/i)
    })

    it('given a few months ago when formatted then uses the "month" unit', () => {
      expect(formatRelativeTime(ago(90 * 86400), NOW)).toMatch(/lun|month/i)
    })

    it('given a year ago when formatted then uses the "year" unit', () => {
      expect(formatRelativeTime(ago(400 * 86400), NOW)).toMatch(/an|year/i)
    })

    it('given an invalid date when formatted then returns the original string', () => {
      expect(formatRelativeTime('not-a-date', NOW)).toBe('not-a-date')
    })
  })

  describe('formatAbsoluteDateTime', () => {
    it('given a valid iso when formatted then returns a locale string containing a year', () => {
      expect(formatAbsoluteDateTime('2026-05-01T10:00:00Z')).toMatch(/2026/)
    })

    it('given an invalid iso when formatted then returns the original', () => {
      expect(formatAbsoluteDateTime('bad')).toBe('bad')
    })
  })
})
