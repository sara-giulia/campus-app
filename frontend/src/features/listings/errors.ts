import { ApiError } from '../../api/errors'
import { errorMessage } from '../../app/errorMessage'
import type { TKey } from '../../i18n/ro'
import { translate } from '../../i18n/store'

// Maps API error codes to field-level and form-level messages for the listing
// forms. Codes come from Listing.Create / UpdateDetails in the domain and from
// the suggestion endpoints. Anything not placed on a field becomes a top-of-form
// alert (same pattern as RegisterPage / MyProfilePage).

export interface FieldErrors {
  title?: string
  description?: string
  price?: string
  category?: string
  condition?: string
}

export interface PlacedError {
  fields: FieldErrors
  form: string | null
}

// Codes that only produce a top-of-form alert.
const FORM_ERROR_KEYS = new Map<string, TKey>([
  ['Listing.NotExpired', 'listings.error.NotExpired'],
  ['Listing.Sold', 'listings.error.Sold'],
  ['Listing.NotFound', 'listings.error.NotFound'],
  ['Listing.NotDraft', 'listings.error.NotDraft'],
  ['Listing.NotOwner', 'listings.error.NotOwner'],
  ['PickupPoint.Inactive', 'listings.error.PickupPointInactive'],
  ['PickupPoint.NotFound', 'listings.error.PickupPointNotFound'],
  ['CustomPickup.LabelEmpty', 'listings.error.CustomPickupLabelEmpty'],
  ['Network.Unreachable', 'common.networkUnreachable'],
])

export function placeListingError(error: ApiError): PlacedError {
  switch (error.code) {
    case 'Listing.TitleEmpty':
      return { fields: { title: translate('listings.error.TitleEmpty') }, form: null }
    case 'Listing.TitleTooLong':
      return { fields: { title: translate('listings.error.TitleTooLong') }, form: null }
    case 'Listing.DescriptionTooLong':
      return { fields: { description: translate('listings.error.DescriptionTooLong') }, form: null }
    case 'Listing.CategoryInvalid':
      return { fields: { category: translate('listings.error.CategoryInvalid') }, form: null }
    case 'Listing.CategoryInactive':
      return { fields: { category: translate('listings.error.CategoryInactive') }, form: null }
    case 'Listing.CategoryRequired':
      return { fields: { category: translate('listings.error.CategoryRequired') }, form: null }
    case 'Listing.ConditionRequired':
      return { fields: { condition: translate('listings.error.ConditionRequired') }, form: null }
    case 'Listing.PriceRequired':
      return { fields: { price: translate('listings.error.PriceRequired') }, form: null }
    case 'Listing.ConditionInvalid':
      return { fields: { condition: translate('listings.error.ConditionInvalid') }, form: null }
    case 'Money.Negative':
    case 'Money.TooManyDecimals':
    case 'Money.OutOfRange':
    case 'Money.Invalid':
      return { fields: { price: translate('listings.error.Money') }, form: null }
    default: {
      const key = FORM_ERROR_KEYS.get(error.code)
      return { fields: {}, form: key ? translate(key) : error.message }
    }
  }
}

export function placeReservationError(error: ApiError): string {
  switch (error.code) {
    case 'Reservation.NotFound':
      return translate('listings.error.ReservationNotFound')
    case 'Listing.NotFound':
      return translate('listings.error.NotFound')
    case 'Reservation.NotAllowed':
      return translate('listings.error.ReservationNotAllowed')
    case 'Reservation.NotActive':
      return translate('listings.error.ReservationNotActive')
    case 'Reservation.Expired':
      return translate('listings.error.ReservationExpired')
    case 'Listing.NotOwner':
      return translate('listings.error.NotSeller')
    case 'Network.Unreachable':
      return translate('common.networkUnreachable')
    default:
      return error.message
  }
}

// POST /listings/{id}/reservations/{reservationId}/confirm (ConfirmSaleHandler, Listing.ConfirmSale).
export function confirmSaleError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'Reservation.Expired':
        return translate('confirmSale.error.Expired')
      case 'Reservation.NotActive':
      case 'Reservation.NotFound':
        return translate('confirmSale.noReservation')
      case 'Listing.NotOwner':
        return translate('confirmSale.error.NotOwner')
    }
  }
  return errorMessage(error)
}
