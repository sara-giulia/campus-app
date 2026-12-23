import { describe, expect, it } from 'vitest'
import { formatReservationDate, reservationTone } from './reservationUtils'

describe('reservationUtils', () => {
  describe('reservationTone', () => {
    it.each([
      ['Active', 'success'],
      ['Completed', 'accent'],
      ['Expired', 'warning'],
      ['Cancelled', 'danger'],
    ] as const)('given status %s then tone is %s', (status, tone) => {
      expect(reservationTone(status)).toBe(tone)
    })

    it('given an unknown status when called then returns neutral', () => {
      expect(reservationTone('something-else' as never)).toBe('neutral')
    })
  })

  describe('formatReservationDate', () => {
    it('given a valid iso date when formatted then uses the current locale', () => {
      const result = formatReservationDate('2026-02-15T10:30:00Z')

      expect(result).not.toBe('2026-02-15T10:30:00Z')
      expect(result).toMatch(/\d{4}/)
    })

    it('given an invalid iso when formatted then returns the original string', () => {
      expect(formatReservationDate('not-a-date')).toBe('not-a-date')
    })
  })
})
