import { describe, expect, it } from 'vitest'
import { browseLink, criteriaFromParams } from './types'

describe('criteriaFromParams', () => {
  it('given no criteria when read then returns null', () => {
    expect(criteriaFromParams(new URLSearchParams())).toBeNull()
  })

  it('given a search keyword when read then returns it on the criteria', () => {
    const params = new URLSearchParams({ search: '  algebra  ' })

    expect(criteriaFromParams(params)).toEqual({
      keyword: 'algebra',
      category: null,
      condition: null,
      minPrice: null,
      maxPrice: null,
    })
  })

  it('given a known category when read then keeps it on the criteria', () => {
    const params = new URLSearchParams({ category: 'Textbook' })

    expect(criteriaFromParams(params)?.category).toBe('Textbook')
  })

  it('given an unknown category when read then drops it from the criteria', () => {
    const params = new URLSearchParams({ category: 'Nope' })

    expect(criteriaFromParams(params)).toBeNull()
  })

  it('given a known condition when read then keeps it on the criteria', () => {
    const params = new URLSearchParams({ condition: 'Good' })

    expect(criteriaFromParams(params)?.condition).toBe('Good')
  })

  it('given a valid minPrice and maxPrice when read then keeps them as numbers', () => {
    const params = new URLSearchParams({ minPrice: '10', maxPrice: '50' })

    expect(criteriaFromParams(params)).toEqual({ keyword: null, category: null, condition: null, minPrice: 10, maxPrice: 50 })
  })

  it('given an invalid price when read then drops it', () => {
    const params = new URLSearchParams({ keyword: 'x', minPrice: 'abc' })

    expect(criteriaFromParams(new URLSearchParams({ search: 'x', minPrice: 'abc' }))?.minPrice).toBeNull()
  })

  it('given an empty price string when read then returns null for that price', () => {
    expect(criteriaFromParams(new URLSearchParams({ search: 'x', minPrice: '   ' }))?.minPrice).toBeNull()
  })
})

describe('browseLink', () => {
  it('given only a keyword when built then adds the search param', () => {
    const link = browseLink({ keyword: 'algebra', category: null, condition: null, minPrice: null, maxPrice: null })

    expect(link).toBe('/listings?search=algebra')
  })

  it('given every criteria when built then adds each one', () => {
    const link = browseLink({ keyword: 'alg', category: 'Textbook', condition: 'Good', minPrice: 10, maxPrice: 50 })

    expect(link).toBe('/listings?search=alg&category=Textbook&condition=Good&minPrice=10&maxPrice=50')
  })

  it('given no criteria when built then returns the listings path with no params', () => {
    const link = browseLink({ keyword: null, category: null, condition: null, minPrice: null, maxPrice: null })

    expect(link).toBe('/listings?')
  })
})
