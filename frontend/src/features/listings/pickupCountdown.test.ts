import { describe, expect, it } from 'vitest'
import { splitHms } from './pickupCountdown'

describe('splitHms', () => {
  it('given 0 seconds then returns all zeros', () => {
    expect(splitHms(0)).toEqual({ hours: 0, minutes: 0, seconds: 0 })
  })

  it('given less than a minute then keeps it in the seconds slot', () => {
    expect(splitHms(59)).toEqual({ hours: 0, minutes: 0, seconds: 59 })
  })

  it('given a full minute then carries into the minutes slot', () => {
    expect(splitHms(60)).toEqual({ hours: 0, minutes: 1, seconds: 0 })
  })

  it('given over an hour then splits into hours, minutes and seconds', () => {
    expect(splitHms(3725)).toEqual({ hours: 1, minutes: 2, seconds: 5 })
  })
})
