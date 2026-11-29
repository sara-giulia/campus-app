import type { ApiError } from '../../api/errors'
import { translate } from '../../i18n/store'

// Maps the API error codes of /api/v1/pickup-points to field-level and form-level messages.
// The codes come from PickupPoint in the domain and from CreatePickupPointHandler /
// UpdatePickupPointHandler.

export interface PickupPointFieldErrors {
  name?: string
  kind?: string
  latitude?: string
  longitude?: string
  isActive?: string
}

export interface PlacedPickupPointError {
  fields: PickupPointFieldErrors
  form: string | null
}

export function placePickupPointError(error: ApiError): PlacedPickupPointError {
  switch (error.code) {
    case 'PickupPoint.NameEmpty':
      return { fields: { name: translate('adminPickupPoints.error.NameEmpty') }, form: null }
    case 'PickupPoint.NameTooLong':
      return { fields: { name: translate('adminPickupPoints.error.NameTooLong') }, form: null }
    case 'PickupPoint.KindInvalid':
    case 'PickupPoint.KindRequired':
      return { fields: { kind: translate('adminPickupPoints.error.KindRequired') }, form: null }
    case 'PickupPoint.IsActiveRequired':
      return { fields: { isActive: translate('adminPickupPoints.error.IsActiveRequired') }, form: null }
    case 'PickupPoint.LatitudeInvalid':
      return { fields: { latitude: translate('adminPickupPoints.error.LatitudeInvalid') }, form: null }
    case 'PickupPoint.LongitudeInvalid':
      return { fields: { longitude: translate('adminPickupPoints.error.LongitudeInvalid') }, form: null }
    case 'PickupPoint.NotFound':
      return { fields: {}, form: translate('adminPickupPoints.error.NotFound') }
    case 'PickupPoint.Duplicate':
      return { fields: {}, form: translate('adminPickupPoints.error.Duplicate') }
    case 'PickupPoint.Inactive':
      return { fields: {}, form: translate('listings.error.PickupPointInactive') }
    default:
      return { fields: {}, form: null }
  }
}
