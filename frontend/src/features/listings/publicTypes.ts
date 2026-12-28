// Shapes of the public listing pages (browse, listing page, similar listings, photos). They mirror
// the API answers in src/CampusMarket.Api/Features/Listings and Features/Photos.
import { formatDate as formatLocalDate, formatNumber } from '../../i18n/format'
import { translate } from '../../i18n/store'
import type { Category, Condition } from './types'

export interface PhotoItem {
  id: string
  listingId: string
  url: string
  // The small version for cards and thumbnails (the same as url for a photo that has none).
  thumbnailUrl: string
  contentType: string
  sizeBytes: number
  createdAt: string
  // Made by the app for a listing without photos: an AI illustration (WebP) or, when no image model
  // is used, the title and category on a coloured picture (SVG). It goes away when the seller adds a
  // real photo.
  isGenerated: boolean
}

// The photos worth showing: the app's own SVG is only a stand-in, the category illustration looks
// better, so it is left out (an AI illustration stays).
export function shownPhotos(items: PhotoItem[]): PhotoItem[] {
  return items.filter((p) => !(p.isGenerated && p.contentType === 'image/svg+xml'))
}

export interface GetListingPhotosResponse {
  items: PhotoItem[]
  count: number
}

export interface SimilarListingItem {
  id: string
  title: string
  category: Category
  condition: Condition
  price: number
  similarity: number
}

export interface GetSimilarListingsResponse {
  items: SimilarListingItem[]
}

export interface PublicProfile {
  id: string
  name: string
  memberSince: string
  averageRating: number | null
  reviewCount: number
  activeListings: PublicListingItem[]
  avatarUrl: string | null
  // The member has the Student-verified badge (Admin, or a @info.uaic.ro email). Defaults to false
  // to stay compatible with API answers from before this field was added.
  studentVerified?: boolean
}

// An Active listing on the public profile, with what its card shows. coverPhotoUrl: the cover's thumbnail,
// null without photos (the card then shows the category illustration).
export interface PublicListingItem {
  id: string
  title: string
  price: number
  category: Category
  condition: Condition
  coverPhotoUrl: string | null
}

export interface MyFavoriteItem {
  listingId: string
  title: string
  category: Category
  condition: Condition
  price: number
  status: 'Draft' | 'Active' | 'Reserved' | 'Sold' | 'Hidden' | 'Expired'
  favoritedAt: string
}

export interface GetMyFavoritesResponse {
  items: MyFavoriteItem[]
  count: number
  totalCount: number
  page: number
  pageSize: number
}

// What the API returns for GET /listings/{id}/share. ogUrl is the API page that serves the Open
// Graph HTML and is what the Share button copies, so WhatsApp and Facebook unfurl a preview card
// with image, title and price; a meta-refresh on that page then sends humans on to canonicalUrl,
// the clean SPA listing URL.
export interface GetListingShareResponse {
  id: string
  title: string
  price: number
  canonicalUrl: string
  ogUrl: string
  imageUrl: string | null
  description: string | null
}

export interface ReserveListingResponse {
  id: string
  listingId: string
  buyerId: string
  createdAt: string
  expiresAt: string
  status: string
}

export type SortOption = 'relevance' | 'newest' | 'price_asc' | 'price_desc'

export const SORT_LABELS: Record<SortOption, string> = {
  get relevance() {
    return translate('listings.sort.relevance')
  },
  get newest() {
    return translate('listings.sort.newest')
  },
  get price_asc() {
    return translate('listings.sort.price_asc')
  },
  get price_desc() {
    return translate('listings.sort.price_desc')
  },
}

// "/api/v1/photos/{id}" from the API, made absolute when the API runs on another origin.
export { photoSrc } from './photoSrc'

export function formatDate(iso: string): string {
  return formatLocalDate(iso, { year: 'numeric', month: 'long', day: 'numeric' })
}

export function formatDateTime(iso: string): string {
  return formatLocalDate(iso, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })
}

export function formatPrice(price: number): string {
  return translate('listings.price', { amount: formatNumber(price) })
}
