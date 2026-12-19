import { describe, expect, it } from 'vitest'
import { isMemberSort, MEMBER_SORTS } from './types'

describe('MEMBER_SORTS', () => {
  it('when read then contains the four allowed sorts', () => {
    expect(MEMBER_SORTS).toEqual(['name', 'name_desc', 'newest', 'oldest'])
  })
})

describe('isMemberSort', () => {
  it.each(['name', 'name_desc', 'newest', 'oldest'])('given the known sort %s when checked then returns true', (value) => {
    expect(isMemberSort(value)).toBe(true)
  })

  it('given null when checked then returns false', () => {
    expect(isMemberSort(null)).toBe(false)
  })

  it('given an unknown value when checked then returns false', () => {
    expect(isMemberSort('other')).toBe(false)
  })
})
