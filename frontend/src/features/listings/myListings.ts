import { translate } from '../../i18n/store'
import type { Category, Condition, ListingStatus } from './types'

// GET /members/me/listings. category, condition and price are null only on a draft saved without them
// (a draft needs just a title). expiresAt: null for a draft that was never published. reservedPrice: what the
// buyer of the active reservation pays (an accepted offer's price, or the listing's price), null without an
// active reservation. reservationId: that reservation, which the seller confirms as sold. reservedByMemberId
// and reservedByName: the buyer of the active reservation, null without one. reservationConversationId: the
// seller's chat with that buyer about this listing; null when the buyer never messaged the seller (the name
// then shows as plain text). coverPhotoUrl: the thumbnail of the first photo (an AI illustration included, not the app's SVG),
// null without photos: the row then shows the category illustration. promotedUntil: end of the paid 7-day
// promotion, null when the listing is not currently promoted.
export type MyListingItem = {
  id: string
  sellerId: string
  title: string
  category: Category | null
  condition: Condition | null
  price: number | null
  status: ListingStatus
  createdAt: string
  expiresAt: string | null
  reservedPrice: number | null
  reservationId: string | null
  reservedByMemberId: string | null
  reservedByName: string | null
  reservationConversationId: string | null
  coverPhotoUrl: string | null
  promotedUntil: string | null
}
export type MyListingsResponse = { items: MyListingItem[]; count: number }

// What a draft still needs before it can be published, in the order of the form, as translated words.
export function missingForPublish(listing: MyListingItem): string[] {
  const missing: string[] = []
  if (listing.category === null) missing.push(translate('myListings.missing.category'))
  if (listing.condition === null) missing.push(translate('myListings.missing.condition'))
  if (listing.price === null) missing.push(translate('myListings.missing.price'))
  return missing
}

const DAY_MS = 24 * 60 * 60 * 1000

// Where a row leads: the public page, or the form for a draft or a hidden listing (no public page for them).
export function rowTarget(listing: MyListingItem): string {
  return listing.status === 'Draft' || listing.status === 'Hidden' ? `/my/listings/${listing.id}/edit` : `/listings/${listing.id}`
}

// "Expiră în X zile" for an active listing; the last day reads "Expiră azi".
export function expiryText(expiresAt: string): string {
  const days = Math.ceil((new Date(expiresAt).getTime() - Date.now()) / DAY_MS)
  if (days <= 0) return translate('myListings.expiresToday')
  if (days === 1) return translate('myListings.expiresTomorrow')
  return translate(days < 20 ? 'myListings.expiresIn' : 'myListings.expiresInDe', { days })
}

export function isPromoted(promotedUntil: string | null): promotedUntil is string {
  return promotedUntil !== null && new Date(promotedUntil).getTime() > Date.now()
}

export function statusTone(status: ListingStatus): 'neutral' | 'success' | 'warning' | 'danger' | 'accent' {
  switch (status) {
    case 'Active':
      return 'success'
    case 'Reserved':
      return 'warning'
    case 'Sold':
      return 'accent'
    case 'Hidden':
    case 'Expired':
      return 'danger'
    default:
      return 'neutral'
  }
}
