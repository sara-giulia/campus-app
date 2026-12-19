import { beforeEach, describe, expect, it } from 'vitest'
import { formatDate, formatNumber, formatRelative, formatRon } from './format'
import { applyLanguage } from './store'

describe('format', () => {
  beforeEach(() => {
    applyLanguage('ro')
  })

  describe('formatDate', () => {
    it('given a date string when formatted then returns a non-empty text', () => {
      expect(formatDate('2026-06-15T12:00:00Z', { year: 'numeric', month: 'short', day: 'numeric' })).not.toBe('')
    })

    it('given a Date object when formatted then returns a non-empty text', () => {
      expect(formatDate(new Date('2026-06-15T12:00:00Z'), { year: 'numeric' })).not.toBe('')
    })

    it('given a number when formatted then returns a non-empty text', () => {
      expect(formatDate(1700000000000, { year: 'numeric' })).not.toBe('')
    })
  })

  describe('formatNumber', () => {
    it('given a number when formatted in en then uses the en-GB grouping', () => {
      applyLanguage('en')

      expect(formatNumber(1250)).toBe('1,250')
    })

    it('given a number when formatted in ro then uses the ro-RO grouping', () => {
      applyLanguage('ro')

      expect(formatNumber(1250)).toBe('1.250')
    })

    it('given options when formatted then applies them', () => {
      applyLanguage('en')

      expect(formatNumber(1.2345, { maximumFractionDigits: 2 })).toBe('1.23')
    })
  })

  describe('formatRon', () => {
    it('given an amount when called then appends RON after the formatted number', () => {
      applyLanguage('en')

      expect(formatRon(1250)).toBe('1,250 RON')
    })
  })

  describe('formatRelative', () => {
    it('given -5 minutes when formatted then returns a non-empty text', () => {
      expect(formatRelative(-5, 'minute')).not.toBe('')
    })

    it('given 0 seconds when formatted then returns a non-empty text', () => {
      expect(formatRelative(0, 'second')).not.toBe('')
    })
  })
})
