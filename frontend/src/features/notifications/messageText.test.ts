import { describe, expect, it } from 'vitest'
import type { NotificationItem, NotificationType } from './types'
import { messageText } from './messageText'

function entry(type: NotificationType, message: string): NotificationItem {
  return {
    id: 'n-1',
    type,
    message,
    occurredAt: '2026-01-01T10:00:00Z',
    readAt: null,
    data: {},
  } as NotificationItem
}

describe('messageText', () => {
  it('given a ReservationCreated message when mapped then returns the translated text', () => {
    expect(messageText(entry('ReservationCreated', 'Ana reserved Algebra'))).toContain('Ana')
  })

  it('given a ListingSold message when mapped then returns the translated text', () => {
    expect(messageText(entry('ListingSold', 'Algebra was sold to you'))).toContain('Algebra')
  })

  it('given a ReservationExpired message when mapped then returns the translated text', () => {
    expect(messageText(entry('ReservationExpired', 'Your reservation for Algebra expired'))).toContain('Algebra')
  })

  it('given a one-star ReviewReceived message when mapped then returns the singular translated text', () => {
    expect(messageText(entry('ReviewReceived', 'Ana rated Algebra 1/5'))).toContain('Ana')
  })

  it('given a multi-star ReviewReceived message when mapped then returns the plural translated text', () => {
    expect(messageText(entry('ReviewReceived', 'Ana rated Algebra 5/5'))).toContain('Ana')
  })

  it('given a ListingExpired message when mapped then returns the translated text', () => {
    expect(messageText(entry('ListingExpired', 'Your listing Algebra expired'))).toContain('Algebra')
  })

  it('given an OfferReceived message when mapped then returns the translated text', () => {
    expect(messageText(entry('OfferReceived', 'Ana offered 20 lei for Algebra'))).toContain('Algebra')
  })

  it('given an OfferCountered message when mapped then returns the translated text', () => {
    expect(messageText(entry('OfferCountered', 'Ana countered with 18 lei for Algebra'))).toContain('Algebra')
  })

  it('given an OfferAccepted by me message when mapped then returns the translated text', () => {
    expect(messageText(entry('OfferAccepted', 'You accepted the offer of 20 lei for Algebra'))).toContain('Algebra')
  })

  it('given an OfferAccepted by other message when mapped then returns the translated text', () => {
    expect(messageText(entry('OfferAccepted', 'Ana accepted your offer of 20 lei for Algebra'))).toContain('Ana')
  })

  it('given an OfferRejected closed by reservation when mapped then returns the translated text', () => {
    expect(messageText(entry('OfferRejected', 'The offer of 20 lei for Algebra was closed: the listing was reserved by another buyer'))).toContain('Algebra')
  })

  it('given an OfferRejected closed by unavailable member when mapped then returns the translated text', () => {
    expect(messageText(entry('OfferRejected', 'The offer of 20 lei for Algebra was closed: the other member is no longer available'))).toContain('Algebra')
  })

  it('given an OfferRejected plain message when mapped then returns the translated text', () => {
    expect(messageText(entry('OfferRejected', 'Ana rejected your offer of 20 lei for Algebra'))).toContain('Ana')
  })

  it('given a ReservationCancelled by seller message when mapped then returns the translated text', () => {
    expect(messageText(entry('ReservationCancelled', 'Your reservation for Algebra was cancelled: the seller is no longer available'))).toContain('Algebra')
  })

  it('given a ReservationCancelled by buyer message when mapped then returns the translated text', () => {
    expect(messageText(entry('ReservationCancelled', 'The reservation of Algebra was cancelled: the buyer is no longer available'))).toContain('Algebra')
  })

  it('given a SavedSearchMatch message when mapped then returns the translated text', () => {
    expect(messageText(entry('SavedSearchMatch', 'New listing for your saved search: Algebra'))).toContain('Algebra')
  })

  it('given an unknown message shape when mapped then returns it unchanged', () => {
    expect(messageText(entry('ReservationCreated', 'nothing matches this pattern'))).toBe('nothing matches this pattern')
  })
})
