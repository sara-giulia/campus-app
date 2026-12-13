import { CATEGORIES, CONDITIONS, type Category, type Condition } from '../listings/types'

// Shapes of the saved searches API. Mirrors
// src/CampusMarket.Api/Features/SavedSearches/SavedSearchResponse.cs and GetMySavedSearchesResponse.cs.

export interface SavedSearchCriteria {
  keyword: string | null
  category: Category | null
  condition: Condition | null
  minPrice: number | null
  maxPrice: number | null
}

export interface SavedSearch extends SavedSearchCriteria {
  id: string
  createdAt: string
}

export interface GetMySavedSearchesResponse {
  items: SavedSearch[]
  count: number
}

function oneOf<T extends string>(value: string | null, allowed: readonly T[]): T | null {
  return allowed.includes(value as T) ? (value as T) : null
}

function price(value: string | null): number | null {
  if (value === null || value.trim() === '') return null
  const parsed = Number(value)
  return Number.isFinite(parsed) ? parsed : null
}

// The criteria of the search shown on /listings (its address), or null when it has none:
// a search without criteria would match every new listing, so it cannot be saved.
// The sort and the pickup point are not criteria of a saved search.
export function criteriaFromParams(params: URLSearchParams): SavedSearchCriteria | null {
  const criteria: SavedSearchCriteria = {
    keyword: params.get('search')?.trim() || null,
    category: oneOf(params.get('category'), CATEGORIES),
    condition: oneOf(params.get('condition'), CONDITIONS),
    minPrice: price(params.get('minPrice')),
    maxPrice: price(params.get('maxPrice')),
  }
  return Object.values(criteria).some((v) => v !== null) ? criteria : null
}

// The /listings address that shows the saved search again.
export function browseLink(criteria: SavedSearchCriteria): string {
  const params = new URLSearchParams()
  if (criteria.keyword) params.set('search', criteria.keyword)
  if (criteria.category) params.set('category', criteria.category)
  if (criteria.condition) params.set('condition', criteria.condition)
  if (criteria.minPrice !== null) params.set('minPrice', String(criteria.minPrice))
  if (criteria.maxPrice !== null) params.set('maxPrice', String(criteria.maxPrice))
  return `/listings?${params.toString()}`
}
