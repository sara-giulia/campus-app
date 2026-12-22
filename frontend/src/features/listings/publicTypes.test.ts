import { describe, expect, it } from 'vitest'
import { applyLanguage } from '../../i18n/store'
import { SORT_LABELS, formatDate, formatDateTime, formatPrice, shownPhotos, type PhotoItem } from './publicTypes'

function photo(partial: Partial<PhotoItem> = {}): PhotoItem {
  return {
    id: 'p-1',
    listingId: 'l-1',
    url: '/photos/p-1',
    thumbnailUrl: '/photos/p-1/thumb',
    contentType: 'image/webp',
    sizeBytes: 1024,
    createdAt: '2026-01-01T00:00:00Z',
    isGenerated: false,
    ...partial,
  }
}

describe('shownPhotos', () => {
  it('given only real photos when filtered then keeps them all', () => {
    const items = [photo({ id: 'a' }), photo({ id: 'b' })]
    expect(shownPhotos(items)).toHaveLength(2)
  })

  it('given a generated SVG when filtered then drops it', () => {
    const items = [photo({ id: 'a', isGenerated: true, contentType: 'image/svg+xml' }), photo({ id: 'b' })]
    expect(shownPhotos(items)).toHaveLength(1)
    expect(shownPhotos(items)[0]!.id).toBe('b')
  })

  it('given a generated non-SVG (AI illustration) when filtered then keeps it', () => {
    const items = [photo({ id: 'a', isGenerated: true, contentType: 'image/webp' })]
    expect(shownPhotos(items)).toHaveLength(1)
  })
})

describe('SORT_LABELS', () => {
  it('has a non-empty label for every sort option', () => {
    applyLanguage('ro')
    expect(SORT_LABELS.relevance).toBeTruthy()
    expect(SORT_LABELS.newest).toBeTruthy()
    expect(SORT_LABELS.price_asc).toBeTruthy()
    expect(SORT_LABELS.price_desc).toBeTruthy()
  })
})

describe('format helpers', () => {
  it('given an iso date when formatted then returns a locale string', () => {
    expect(formatDate('2026-02-15T10:30:00Z')).toMatch(/\d{4}/)
  })

  it('given an iso date when formatDateTime is called then includes hour and minute', () => {
    expect(formatDateTime('2026-02-15T10:30:00Z')).toMatch(/\d{2}:\d{2}/)
  })

  it('given a numeric price when formatPrice is called then returns a translated price string', () => {
    applyLanguage('ro')
    expect(formatPrice(99)).toContain('99')
  })
})
