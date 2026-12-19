import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { placePickupPointError } from './errors'

describe('placePickupPointError', () => {
  it.each([
    ['PickupPoint.NameEmpty', 'name', t('adminPickupPoints.error.NameEmpty')],
    ['PickupPoint.NameTooLong', 'name', t('adminPickupPoints.error.NameTooLong')],
    ['PickupPoint.KindInvalid', 'kind', t('adminPickupPoints.error.KindRequired')],
    ['PickupPoint.KindRequired', 'kind', t('adminPickupPoints.error.KindRequired')],
    ['PickupPoint.IsActiveRequired', 'isActive', t('adminPickupPoints.error.IsActiveRequired')],
    ['PickupPoint.LatitudeInvalid', 'latitude', t('adminPickupPoints.error.LatitudeInvalid')],
    ['PickupPoint.LongitudeInvalid', 'longitude', t('adminPickupPoints.error.LongitudeInvalid')],
  ])('given ApiError %s when placed then puts the text on the %s field', (code, field, text) => {
    const placed = placePickupPointError(new ApiError(400, code, ''))

    expect(placed.fields[field as keyof typeof placed.fields]).toBe(text)
    expect(placed.form).toBeNull()
  })

  it.each([
    ['PickupPoint.NotFound', t('adminPickupPoints.error.NotFound')],
    ['PickupPoint.Duplicate', t('adminPickupPoints.error.Duplicate')],
    ['PickupPoint.Inactive', t('listings.error.PickupPointInactive')],
  ])('given ApiError %s when placed then puts the text on the form alert', (code, text) => {
    expect(placePickupPointError(new ApiError(400, code, ''))).toEqual({ fields: {}, form: text })
  })

  it('given an unknown code when placed then returns empty errors', () => {
    expect(placePickupPointError(new ApiError(500, 'Other', 'oops'))).toEqual({ fields: {}, form: null })
  })
})
