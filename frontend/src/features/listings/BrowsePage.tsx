import type { FormEvent } from 'react'
import { SaveSearchButton } from '../saved-searches/SaveSearchButton'
import { BrowseFilters } from './BrowseFilters'
import { BrowseHero } from './BrowseHero'
import { BrowseResults } from './BrowseResults'
import { FILTER_KEYS, PAGE_SIZE, readForm } from './browseForm'
import { useListingSearch } from './useListingSearch'
import './browse.css'

// Search and filters live in the address (?search=…&category=…&page=2), so a search can be
// shared, the back button works and a refresh keeps it. GET /api/v1/listings returns only Active listings.
// The "closest" sort is a UI-only toggle: when on, the viewer's browser geolocation is used to sort
// the current page client-side. The coordinates NEVER leave the browser (no server call with them).
export function BrowsePage() {
  const search = useListingSearch()
  const { params, setParams, page, form, setForm, data, error, sortedItems, closestOn, setClosestOn, activePickupPoints, geo } = search

  function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const next = new URLSearchParams()
    for (const key of FILTER_KEYS) {
      const value = form[key].trim()
      if (value) next.set(key, value)
    }
    setParams(next)
  }

  function reset() {
    setForm(readForm(new URLSearchParams()))
    setParams(new URLSearchParams())
  }

  function goToPage(targetPage: number) {
    const next = new URLSearchParams(params)
    next.set('page', String(targetPage))
    setParams(next)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / PAGE_SIZE)) : 1
  // The applied filters (from the address). The two price ends count as one; the order is not a filter.
  const activeFilters = [
    params.get('category'),
    params.get('condition'),
    params.get('pickupPointId'),
    params.get('minPrice') || params.get('maxPrice'),
    params.get('verifiedSellerOnly'),
  ].filter(Boolean).length

  return (
    <div className="browse">
      <BrowseHero searchText={form.search} onSearchChange={(value) => setForm({ ...form, search: value })} onSubmit={apply} />

      <div className="browse__layout">
        <BrowseFilters
          form={form}
          onFormChange={setForm}
          activePickupPoints={activePickupPoints}
          closestOn={closestOn}
          onClosestChange={setClosestOn}
          activeFilters={activeFilters}
          onApply={apply}
          onReset={reset}
        />

        <section className="browse__results">
          <SaveSearchButton params={params} />
          <BrowseResults
            data={data}
            error={error}
            sortedItems={sortedItems}
            page={page}
            totalPages={totalPages}
            onPageChange={goToPage}
            closestOn={closestOn}
            geo={geo}
          />
        </section>
      </div>
    </div>
  )
}
