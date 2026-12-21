import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { confirmSaleError, placeListingError, placeReservationError } from './errors'

describe('placeListingError', () => {
  it.each([
    ['Listing.TitleEmpty', 'title', t('listings.error.TitleEmpty')],
    ['Listing.TitleTooLong', 'title', t('listings.error.TitleTooLong')],
    ['Listing.DescriptionTooLong', 'description', t('listings.error.DescriptionTooLong')],
    ['Listing.CategoryInvalid', 'category', t('listings.error.CategoryInvalid')],
    ['Listing.CategoryInactive', 'category', t('listings.error.CategoryInactive')],
    ['Listing.CategoryRequired', 'category', t('listings.error.CategoryRequired')],
    ['Listing.ConditionRequired', 'condition', t('listings.error.ConditionRequired')],
    ['Listing.PriceRequired', 'price', t('listings.error.PriceRequired')],
    ['Listing.ConditionInvalid', 'condition', t('listings.error.ConditionInvalid')],
  ])('given ApiError %s when placed then puts the text on the %s field', (code, field, text) => {
    const placed = placeListingError(new ApiError(400, code, ''))

    expect(placed.fields[field as keyof typeof placed.fields]).toBe(text)
    expect(placed.form).toBeNull()
  })

  it.each(['Money.Negative', 'Money.TooManyDecimals', 'Money.OutOfRange', 'Money.Invalid'])(
    'given a %s money error when placed then puts the message on the price field',
    (code) => {
      expect(placeListingError(new ApiError(400, code, '')).fields.price).toBe(t('listings.error.Money'))
    },
  )

  it.each([
    ['Listing.NotExpired', t('listings.error.NotExpired')],
    ['Listing.Sold', t('listings.error.Sold')],
    ['Listing.NotFound', t('listings.error.NotFound')],
    ['Listing.NotDraft', t('listings.error.NotDraft')],
    ['Listing.NotOwner', t('listings.error.NotOwner')],
    ['PickupPoint.Inactive', t('listings.error.PickupPointInactive')],
    ['PickupPoint.NotFound', t('listings.error.PickupPointNotFound')],
    ['CustomPickup.LabelEmpty', t('listings.error.CustomPickupLabelEmpty')],
    ['Network.Unreachable', t('common.networkUnreachable')],
  ])('given a %s form error when placed then puts the text on the form alert', (code, text) => {
    expect(placeListingError(new ApiError(400, code, ''))).toEqual({ fields: {}, form: text })
  })

  it('given an unknown ApiError code when placed then shows its message on the form alert', () => {
    expect(placeListingError(new ApiError(500, 'Other', 'ceva nu a mers'))).toEqual({ fields: {}, form: 'ceva nu a mers' })
  })
})

describe('placeReservationError', () => {
  it.each([
    ['Reservation.NotFound', t('listings.error.ReservationNotFound')],
    ['Listing.NotFound', t('listings.error.NotFound')],
    ['Reservation.NotAllowed', t('listings.error.ReservationNotAllowed')],
    ['Reservation.NotActive', t('listings.error.ReservationNotActive')],
    ['Reservation.Expired', t('listings.error.ReservationExpired')],
    ['Listing.NotOwner', t('listings.error.NotSeller')],
    ['Network.Unreachable', t('common.networkUnreachable')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(placeReservationError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown ApiError code when mapped then returns its message', () => {
    expect(placeReservationError(new ApiError(500, 'Other', 'oops'))).toBe('oops')
  })
})

describe('confirmSaleError', () => {
  it.each([
    ['Reservation.Expired', t('confirmSale.error.Expired')],
    ['Reservation.NotActive', t('confirmSale.noReservation')],
    ['Reservation.NotFound', t('confirmSale.noReservation')],
    ['Listing.NotOwner', t('confirmSale.error.NotOwner')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(confirmSaleError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown ApiError code when mapped then falls back to the shared errorMessage', () => {
    expect(confirmSaleError(new ApiError(500, 'Other', 'oops'))).toBe('oops')
  })

  it('given a non-ApiError when mapped then returns the unexpected error', () => {
    expect(confirmSaleError(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})
