import { describe, expect, it } from 'vitest'
import { buildQuery, FILTER_KEYS, PAGE_SIZE, parsePrice, PRICE_MAX, readForm } from './browseForm'

describe('browseForm', () => {
  describe('readForm', () => {
    it('given empty params when read then returns empty strings for every filter', () => {
      expect(readForm(new URLSearchParams())).toEqual({
        search: '',
        category: '',
        condition: '',
        minPrice: '',
        maxPrice: '',
        sort: '',
        pickupPointId: '',
        verifiedSellerOnly: '',
      })
    })

    it('given values in params when read then returns them', () => {
      const params = new URLSearchParams(
        'search=casio&category=Electronics&minPrice=10&maxPrice=50&sort=price_asc&pickupPointId=pp-1&condition=Good&verifiedSellerOnly=true',
      )

      expect(readForm(params)).toEqual({
        search: 'casio',
        category: 'Electronics',
        condition: 'Good',
        minPrice: '10',
        maxPrice: '50',
        sort: 'price_asc',
        pickupPointId: 'pp-1',
        verifiedSellerOnly: 'true',
      })
    })
  })

  describe('buildQuery', () => {
    it('given no filters when built then only pagination is set', () => {
      const q = buildQuery(new URLSearchParams(), 2)

      expect(q).toBe(`page=2&pageSize=${PAGE_SIZE}`)
    })

    it('given each supported filter when built then is preserved', () => {
      const params = new URLSearchParams()
      for (const key of FILTER_KEYS) params.set(key, `v-${key}`)

      const q = buildQuery(params, 1)

      for (const key of FILTER_KEYS) expect(q).toContain(`${key}=v-${key}`)
    })

    it('given an empty-string filter when built then it is omitted', () => {
      const params = new URLSearchParams('search=')

      expect(buildQuery(params, 1)).not.toContain('search')
    })
  })

  describe('parsePrice', () => {
    it('given empty when parsed then returns the fallback', () => {
      expect(parsePrice('', 0)).toBe(0)
    })

    it('given a negative number when parsed then clamps to 0', () => {
      expect(parsePrice('-100', 0)).toBe(0)
    })

    it('given a number over PRICE_MAX when parsed then clamps to PRICE_MAX', () => {
      expect(parsePrice('99999', 0)).toBe(PRICE_MAX)
    })

    it('given a non-finite value when parsed then returns the fallback', () => {
      expect(parsePrice('abc', 7)).toBe(7)
    })

    it('given a float when parsed then rounds it', () => {
      expect(parsePrice('42.6', 0)).toBe(43)
    })
  })
})
