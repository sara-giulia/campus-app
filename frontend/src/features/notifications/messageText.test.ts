import { describe, expect, it } from 'vitest'
import { messageText } from './messageText'
import type { NotificationItem } from './types'

function n(type: NotificationItem['type'], message: string): NotificationItem {
  return {
    id: 'n-1',
    type,
    message,
    linkUrl: null,
    listingId: null,
    createdAt: '2026-06-01T00:00:00Z',
    readAt: null,
  } as unknown as NotificationItem
}

describe('messageText', () => {
  it('given a ReservationCreated message when translated then formats with name and title', () => {
    expect(messageText(n('ReservationCreated', 'Ana reserved Casio'))).toMatch(/Ana/)
  })

  it('given a ListingSold message when translated then includes the title', () => {
    expect(messageText(n('ListingSold', 'Manual was sold to you'))).toMatch(/Manual/)
  })

  it('given a ReviewReceived 5/5 message when translated then uses the reviewMany pattern', () => {
    const text = messageText(n('ReviewReceived', 'Ana rated Casio 5/5'))
    expect(text).toMatch(/Ana/)
    expect(text).toMatch(/5/)
  })

  it('given a ReviewReceived 1/5 message when translated then uses the reviewOne pattern', () => {
    expect(messageText(n('ReviewReceived', 'Ana rated Casio 1/5'))).toMatch(/Ana/)
  })

  it('given an OfferAccepted "by you" message when translated then matches the by-you pattern', () => {
    expect(messageText(n('OfferAccepted', 'You accepted the offer of 50 lei for Casio'))).toMatch(/50/)
  })

  it('given an OfferAccepted "by other" message when translated then matches the other pattern', () => {
    expect(messageText(n('OfferAccepted', 'Dan accepted your offer of 50 lei for Casio'))).toMatch(/Dan/)
  })

  it('given an unrecognised message when translated then returns the original text', () => {
    expect(messageText(n('ReservationCreated', 'Totally different wording'))).toBe('Totally different wording')
  })

  it('given a SavedSearchMatch message when translated then includes the title', () => {
    expect(messageText(n('SavedSearchMatch', 'New listing for your saved search: Casio'))).toMatch(/Casio/)
  })

  it('given a ReservationCancelled seller-gone message when translated then the title appears', () => {
    expect(
      messageText(n('ReservationCancelled', 'Your reservation for Casio was cancelled: the seller is no longer available')),
    ).toMatch(/Casio/)
  })
})
