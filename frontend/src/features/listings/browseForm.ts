import type { SortOption } from './publicTypes'

export const PAGE_SIZE = 12
// With a search the default order is "relevance" (the words first, then the meaning); without one, "newest".
export const PRICE_SORTS: SortOption[] = ['price_asc', 'price_desc']
export const FILTER_KEYS = ['search', 'category', 'condition', 'minPrice', 'maxPrice', 'sort', 'pickupPointId', 'verifiedSellerOnly'] as const
// The price slider spans 0 – PRICE_MAX lei in steps of PRICE_STEP. At the top end we treat the
// upper handle as "no limit" and leave maxPrice empty in the URL, so expensive items are not hidden.
export const PRICE_MAX = 2000
export const PRICE_STEP = 10

export type BrowseFormState = Record<(typeof FILTER_KEYS)[number], string>

export function readForm(params: URLSearchParams): BrowseFormState {
  return {
    search: params.get('search') ?? '',
    category: params.get('category') ?? '',
    condition: params.get('condition') ?? '',
    minPrice: params.get('minPrice') ?? '',
    maxPrice: params.get('maxPrice') ?? '',
    sort: params.get('sort') ?? '',
    pickupPointId: params.get('pickupPointId') ?? '',
    // Browse sidebar's "Only verified sellers" checkbox — URL encodes it as ?verifiedSellerOnly=true,
    // omitted otherwise. The checkbox pulls listings whose seller is Student-verified (Member.IsStudentVerified).
    verifiedSellerOnly: params.get('verifiedSellerOnly') ?? '',
  }
}

export function buildQuery(params: URLSearchParams, page: number): string {
  const query = new URLSearchParams()
  for (const key of FILTER_KEYS) {
    const value = params.get(key)
    if (value) query.set(key, value)
  }
  query.set('page', String(page))
  query.set('pageSize', String(PAGE_SIZE))
  return query.toString()
}

export function parsePrice(value: string, fallback: number): number {
  if (value === '') return fallback
  const parsed = Number(value)
  if (!Number.isFinite(parsed)) return fallback
  return Math.max(0, Math.min(PRICE_MAX, Math.round(parsed)))
}
