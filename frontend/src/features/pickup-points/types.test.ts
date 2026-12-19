import { describe, expect, it } from 'vitest'
import { DEFAULT_LAT, DEFAULT_LNG, PICKUP_POINT_KINDS } from './types'

describe('pickup-points types', () => {
  it('given PICKUP_POINT_KINDS when read then contains the four kinds', () => {
    expect(PICKUP_POINT_KINDS).toEqual(['Dorm', 'Faculty', 'Library', 'Other'])
  })

  it('given DEFAULT_LAT and DEFAULT_LNG when read then are the Iași coordinates', () => {
    expect(DEFAULT_LAT).toBeCloseTo(47.16, 1)
    expect(DEFAULT_LNG).toBeCloseTo(27.6, 1)
  })
})
