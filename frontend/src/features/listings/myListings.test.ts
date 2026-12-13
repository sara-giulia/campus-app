import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { expiryText, isPromoted, missingForPublish, rowTarget, statusTone, type MyListingItem } from './myListings'
import { t } from '../../test/render'

function listing(partial: Partial<MyListingItem> = {}): MyListingItem {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Manual',
    category: 'Textbook',
    condition: 'Good',
    price: 50,
    status: 'Active',
    createdAt: '2026-01-01T00:00:00Z',
    expiresAt: null,
    reservedPrice: null,
    reservationId: null,
    reservedByMemberId: null,
    reservedByName: null,
    reservationConversationId: null,
    coverPhotoUrl: null,
    promotedUntil: null,
    ...partial,
  }
}

describe('myListings utils', () => {
  describe('missingForPublish', () => {
    it('given a complete draft when checked then nothing is missing', () => {
      expect(missingForPublish(listing())).toEqual([])
    })

    it('given a draft with missing fields when checked then returns them in order', () => {
      expect(missingForPublish(listing({ category: null, condition: null, price: null }))).toEqual([
        t('myListings.missing.category'),
        t('myListings.missing.condition'),
        t('myListings.missing.price'),
      ])
    })
  })

  describe('rowTarget', () => {
    it.each([
      ['Draft', '/my/listings/l-1/edit'],
      ['Hidden', '/my/listings/l-1/edit'],
      ['Active', '/listings/l-1'],
      ['Sold', '/listings/l-1'],
    ] as const)('given status %s then rowTarget is %s', (status, expected) => {
      expect(rowTarget(listing({ status }))).toBe(expected)
    })
  })

  describe('expiryText', () => {
    beforeEach(() => {
      vi.useFakeTimers()
      vi.setSystemTime(new Date('2026-06-01T00:00:00Z'))
    })
    afterEach(() => vi.useRealTimers())

    it('given today when queried then returns the today label', () => {
      expect(expiryText('2026-06-01T00:00:00Z')).toBe(t('myListings.expiresToday'))
    })

    it('given tomorrow when queried then returns the tomorrow label', () => {
      expect(expiryText('2026-06-02T00:00:00Z')).toBe(t('myListings.expiresTomorrow'))
    })

    it('given a few days away when queried then uses the plural "days" form', () => {
      expect(expiryText('2026-06-04T00:00:00Z')).toBe(t('myListings.expiresIn', { days: 3 }))
    })

    it('given many days when queried then uses the "de" variant', () => {
      expect(expiryText('2026-07-01T00:00:00Z')).toBe(t('myListings.expiresInDe', { days: 30 }))
    })
  })

  describe('isPromoted', () => {
    beforeEach(() => {
      vi.useFakeTimers()
      vi.setSystemTime(new Date('2026-06-01T00:00:00Z'))
    })
    afterEach(() => vi.useRealTimers())

    it('given null when checked then is not promoted', () => {
      expect(isPromoted(null)).toBe(false)
    })

    it('given a future date when checked then is promoted', () => {
      expect(isPromoted('2026-07-01T00:00:00Z')).toBe(true)
    })

    it('given a past date when checked then is not promoted', () => {
      expect(isPromoted('2026-05-01T00:00:00Z')).toBe(false)
    })
  })

  describe('statusTone', () => {
    it.each([
      ['Active', 'success'],
      ['Reserved', 'warning'],
      ['Sold', 'accent'],
      ['Hidden', 'danger'],
      ['Expired', 'danger'],
      ['Draft', 'neutral'],
    ] as const)('given status %s then tone is %s', (status, tone) => {
      expect(statusTone(status)).toBe(tone)
    })
  })
})
