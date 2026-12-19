import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { offerErrorMessage } from './errors'

describe('offerErrorMessage', () => {
  it.each([
    'Offer.NotFound',
    'Offer.OwnListing',
    'Offer.ListingNotActive',
    'Offer.AmountInvalid',
    'Offer.AmountTooHigh',
    'Offer.AlreadyPending',
    'Offer.NotPending',
    'Offer.NotRecipient',
    'Offer.NotParticipant',
    'Offer.NotBuyer',
    'Offer.NotOwnOffer',
    'Offer.BuyerReservationLimit',
  ])('given ApiError with code %s when mapped then returns the translated text for it', (code) => {
    const text = offerErrorMessage(new ApiError(400, code, ''))

    expect(text).toBe(t(`offers.error.${code}` as never))
  })

  it('given an unknown ApiError code when mapped then falls back to the shared errorMessage', () => {
    expect(offerErrorMessage(new ApiError(500, 'Other', 'oops'))).toBe('oops')
  })

  it('given a non-ApiError when mapped then falls back to the shared errorMessage', () => {
    expect(offerErrorMessage(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})
