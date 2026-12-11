import { useEffect, useMemo, useState, type CSSProperties, type FormEvent, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Button, EmptyState, Loading, Pagination } from '../../app/ui'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { ListingGrid } from './ListingCard'
import { SORT_LABELS, type SortOption } from './publicTypes'
import { useCategories } from './categories'
import { CATEGORIES, CONDITIONS, CONDITION_LABELS, type GetListingsResponse, type ListingSummary } from './types'
import './browse.css'
import { useLanguage, useT } from '../../i18n/LanguageContext'
import { usePickupPoints } from '../pickup-points/pickupPoints'
import { haversineKm, useGeolocation } from '../pickup-points/distance'
import { kindLabel } from '../pickup-points/labels'
import { SaveSearchButton } from '../saved-searches/SaveSearchButton'

const PAGE_SIZE = 12
// With a search the default order is "relevance" (the words first, then the meaning); without one, "newest".
const PRICE_SORTS: SortOption[] = ['price_asc', 'price_desc']
const FILTER_KEYS = ['search', 'category', 'condition', 'minPrice', 'maxPrice', 'sort', 'pickupPointId'] as const
// The price slider spans 0 – PRICE_MAX lei in steps of PRICE_STEP. At the top end we treat the
// upper handle as "no limit" and leave maxPrice empty in the URL, so expensive items are not hidden.
const PRICE_MAX = 2000
const PRICE_STEP = 10

// Search and filters live in the address (?search=…&category=…&page=2), so a search can be
// shared, the back button works and a refresh keeps it. GET /api/v1/listings returns only Active listings.
// The "closest" sort is a UI-only toggle: when on, the viewer's browser geolocation is used to sort
// the current page client-side. The coordinates NEVER leave the browser (no server call with them).
export function BrowsePage() {
  const t = useT()
  const { language } = useLanguage()
  const { labelOf } = useCategories()
  const [params, setParams] = useSearchParams()
  const page = Math.max(1, Number(params.get('page')) || 1)

  const [form, setForm] = useState(() => readForm(params))
  const [data, setData] = useState<GetListingsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [closestOn, setClosestOn] = useState(false)
  // Only for phones: the CSS shows the filters all the time on wider screens.
  const [filtersOpen, setFiltersOpen] = useState(false)

  // On the English site the cards show the cached English titles (the API keeps the original when there is none).
  const query = buildQuery(params, page) + (language === 'en' ? '&lang=en' : '')
  const { points: pickupPoints } = usePickupPoints()
  const activePickupPoints = pickupPoints.filter((p) => p.isActive)
  const geo = useGeolocation(closestOn)

  // Client-side sort by distance: map each listing to its pickup point (if any) and the
  // haversine distance between that point and the viewer's current location. Listings
  // without a pickup point, or whose point is not in the cache yet, come last in their
  // original order.
  const sortedItems = useMemo<ListingSummary[]>(() => {
    const items = data?.items ?? []
    if (!closestOn || geo.status !== 'ready' || geo.coords === null) return items
    const viewer = geo.coords
    const byId = new Map(pickupPoints.map((p) => [p.id, p]))
    return items
      .map((listing, index): { listing: ListingSummary; distance: number; index: number } => {
        const point = listing.pickupPointId ? byId.get(listing.pickupPointId) ?? null : null
        const distance = point
          ? haversineKm(viewer, { latitude: point.latitude, longitude: point.longitude })
          : Number.POSITIVE_INFINITY
        return { listing, distance, index }
      })
      .sort((a, b) => (a.distance - b.distance) || (a.index - b.index))
      .map((entry) => entry.listing)
  }, [data, closestOn, geo, pickupPoints])

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetListingsResponse>(`/listings?${query}`, { signal: controller.signal })
      .then((result) => {
        setData(result)
        setError(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
  }, [query])

  function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const next = new URLSearchParams()
    for (const key of FILTER_KEYS) {
      const value = form[key].trim()
      if (value) next.set(key, value)
    }
    setParams(next)
    setFiltersOpen(false)
  }

  function reset() {
    setForm(readForm(new URLSearchParams()))
    setParams(new URLSearchParams())
  }

  function goToPage(p: number) {
    const next = new URLSearchParams(params)
    next.set('page', String(p))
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
  ].filter(Boolean).length
  let toggleLabel = t('listings.browse.filtersShow')
  if (filtersOpen) toggleLabel = t('listings.browse.filtersClose')
  else if (activeFilters > 0) toggleLabel = t('listings.browse.filtersShowCount', { count: activeFilters })

  return (
    <div className="browse">
      <section className="browse__hero" aria-labelledby="browse-hero-title">
        <div className="browse__hero-text">
          <p className="browse__hero-eyebrow">{t('listings.browse.eyebrow')}</p>
          <h1 id="browse-hero-title" className="browse__hero-title">{t('listings.browse.title')}</h1>
          <p className="browse__hero-lead">{t('listings.browse.lead')}</p>
          <form className="browse__hero-search" onSubmit={apply} role="search">
            <span className="browse__hero-search-icon" aria-hidden="true">
              <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                <circle cx="11" cy="11" r="7" />
                <line x1="21" y1="21" x2="16.65" y2="16.65" />
              </svg>
            </span>
            <input
              className="browse__hero-input"
              type="search"
              aria-label={t('listings.browse.search')}
              placeholder={t('listings.browse.searchPlaceholder')}
              value={form.search}
              onChange={(e) => setForm({ ...form, search: e.target.value })}
            />
            <Button type="submit" className="browse__hero-submit">{t('listings.browse.search')}</Button>
          </form>
          <p className="browse__hero-photo-cta">
            <Link to="/listings/search/photo" className="browse__hero-photo-link">
              <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3" y="5" width="18" height="14" rx="2" />
                <circle cx="12" cy="12" r="3" />
                <path d="M3 8l3-3h3l2-2h4l2 2h3l3 3" />
              </svg>
              {t('listings.browse.searchByPhoto')}
            </Link>
          </p>
        </div>
      </section>

      <div className="browse__layout">
        <aside className="browse__sidebar" aria-label={t('listings.browse.eyebrow')}>
          <Button
            variant="secondary"
            className="browse__filters-toggle"
            aria-expanded={filtersOpen}
            aria-controls="browse-filters"
            onClick={() => setFiltersOpen((open) => !open)}
          >
            {toggleLabel}
          </Button>
          <form id="browse-filters" className={`browse__filters${filtersOpen ? ' browse__filters--open' : ''}`} onSubmit={apply}>
            <h2 className="browse__filters-title">{t('listings.browse.filters')}</h2>

            <fieldset className="browse__group">
              <legend className="browse__group-title">{t('listings.browse.category')}</legend>
              <SelectField label="" value={form.category} onChange={(v) => setForm({ ...form, category: v })}>
                <option value="">{t('listings.browse.all')}</option>
                {CATEGORIES.map((c) => (
                  <option key={c} value={c}>
                    {labelOf(c)}
                  </option>
                ))}
              </SelectField>
            </fieldset>

            <fieldset className="browse__group">
              <legend className="browse__group-title">{t('listings.browse.price')}</legend>
              <PriceRangeSlider
                min={0}
                max={PRICE_MAX}
                step={PRICE_STEP}
                from={parsePrice(form.minPrice, 0)}
                to={parsePrice(form.maxPrice, PRICE_MAX)}
                onChange={(from, to) =>
                  setForm({
                    ...form,
                    minPrice: from <= 0 ? '' : String(from),
                    maxPrice: to >= PRICE_MAX ? '' : String(to),
                  })
                }
                labelMin={t('listings.browse.minPrice')}
                labelMax={t('listings.browse.maxPrice')}
                captionMin={t('listings.browse.priceMinShort')}
                captionMax={t('listings.browse.priceMaxShort')}
              />
            </fieldset>

            <fieldset className="browse__group">
              <legend className="browse__group-title">{t('listings.browse.condition')}</legend>
              <SelectField label="" value={form.condition} onChange={(v) => setForm({ ...form, condition: v })}>
                <option value="">{t('listings.browse.any')}</option>
                {CONDITIONS.map((c) => (
                  <option key={c} value={c}>
                    {CONDITION_LABELS[c]}
                  </option>
                ))}
              </SelectField>
            </fieldset>

            <fieldset className="browse__group">
              <legend className="browse__group-title">{t('pickupPoints.browse.filterLabel')}</legend>
              <SelectField label="" value={form.pickupPointId} onChange={(v) => setForm({ ...form, pickupPointId: v })}>
                <option value="">{t('pickupPoints.browse.filterAll')}</option>
                {activePickupPoints.map((p) => (
                  <option key={p.id} value={p.id}>
                    {kindLabel(p.kind)} · {p.name}
                  </option>
                ))}
              </SelectField>
              <label className="browse__closest">
                <input
                  type="checkbox"
                  checked={closestOn}
                  onChange={(e) => setClosestOn(e.target.checked)}
                />
                <span>{t('pickupPoints.browse.sortClosest')}</span>
              </label>
            </fieldset>

            <fieldset className="browse__group">
              <legend className="browse__group-title">{t('listings.browse.order')}</legend>
              <SelectField label="" value={form.sort} onChange={(v) => setForm({ ...form, sort: v })}>
                <option value="">{form.search.trim() ? SORT_LABELS.relevance : SORT_LABELS.newest}</option>
                {form.search.trim() && <option value="newest">{SORT_LABELS.newest}</option>}
                {PRICE_SORTS.map((s) => (
                  <option key={s} value={s}>
                    {SORT_LABELS[s]}
                  </option>
                ))}
              </SelectField>
            </fieldset>

            <div className="browse__filter-actions">
              <Button type="submit">{t('listings.browse.apply')}</Button>
              <Button variant="ghost" onClick={reset}>
                {t('listings.browse.reset')}
              </Button>
            </div>
          </form>
        </aside>

        <section className="browse__results">
          <SaveSearchButton params={params} />
          {error && <Alert tone="error">{error}</Alert>}
          {!error && data === null && <Loading text={t('listings.browse.loading')} />}
          {!error && data !== null && data.totalCount === 0 && (
            <EmptyState illustration={EMPTY_ILLUSTRATION} title={t('listings.browse.noneTitle')}>{t('listings.browse.noneText')}</EmptyState>
          )}
          {closestOn && geo.status === 'loading' && <p className="browse__hint">{t('pickupPoints.distance.checking')}</p>}
          {closestOn && geo.status === 'denied' && <p className="browse__hint">{t('pickupPoints.distance.denied')}</p>}
          {closestOn && (geo.status === 'unavailable' || geo.status === 'error') && (
            <p className="browse__hint">{t('pickupPoints.distance.unavailable')}</p>
          )}
          {closestOn && geo.status === 'ready' && (
            <p className="browse__hint">{t('pickupPoints.browse.sortClosestHint')}</p>
          )}
          {!error && data !== null && data.totalCount > 0 && (
            <>
              <p className="browse__count">
                {data.totalCount === 1 ? t('listings.browse.countOne') : t('listings.browse.countMany', { count: data.totalCount })}
              </p>
              {sortedItems.some((l) => l.match === 'Meaning') && (
                <p className="browse__hint">{t('listings.browse.meaningHint')}</p>
              )}
              <ListingGrid listings={sortedItems} />
              <Pagination page={page} totalPages={totalPages} onChange={goToPage} />
            </>
          )}
        </section>
      </div>
    </div>
  )
}

function readForm(params: URLSearchParams) {
  return {
    search: params.get('search') ?? '',
    category: params.get('category') ?? '',
    condition: params.get('condition') ?? '',
    minPrice: params.get('minPrice') ?? '',
    maxPrice: params.get('maxPrice') ?? '',
    sort: params.get('sort') ?? '',
    pickupPointId: params.get('pickupPointId') ?? '',
  }
}

function buildQuery(params: URLSearchParams, page: number): string {
  const q = new URLSearchParams()
  for (const key of FILTER_KEYS) {
    const value = params.get(key)
    if (value) q.set(key, value)
  }
  q.set('page', String(page))
  q.set('pageSize', String(PAGE_SIZE))
  return q.toString()
}

function SelectField({ label, value, onChange, children }: { label: string; value: string; onChange: (value: string) => void; children: ReactNode }) {
  return (
    <label className="field">
      {label && <span className="field__label">{label}</span>}
      <select className="field__input browse__select" value={value} onChange={(e) => onChange(e.target.value)}>
        {children}
      </select>
    </label>
  )
}

function parsePrice(value: string, fallback: number): number {
  if (value === '') return fallback
  const n = Number(value)
  if (!Number.isFinite(n)) return fallback
  return Math.max(0, Math.min(PRICE_MAX, Math.round(n)))
}

// Two overlapping range inputs with a shared coloured segment between the thumbs. The thumbs
// themselves are interactive (pointer-events: auto in CSS); the invisible tracks are not, so
// neither input steals clicks from the other. When the min handle is dragged past the max
// handle (or vice versa) we pin them together instead of swapping, which keeps the drag stable.
// The +/- buttons step the corresponding handle by `step`, pinned to the other. Min and max sit on
// two rows (short caption left, stepper right) so both fit the narrow 240px filter sidebar.
function PriceRangeSlider({
  min,
  max,
  step,
  from,
  to,
  onChange,
  labelMin,
  labelMax,
  captionMin,
  captionMax,
}: Readonly<{
  min: number
  max: number
  step: number
  from: number
  to: number
  onChange: (from: number, to: number) => void
  labelMin: string
  labelMax: string
  captionMin: string
  captionMax: string
}>) {
  const range = max - min
  const fromPct = range > 0 ? ((from - min) / range) * 100 : 0
  const toPct = range > 0 ? ((to - min) / range) * 100 : 100
  const trackStyle = { ['--from' as string]: `${fromPct}%`, ['--to' as string]: `${toPct}%` } as CSSProperties
  const stepFrom = (delta: number) => {
    const next = Math.max(min, Math.min(to, from + delta))
    if (next !== from) onChange(next, to)
  }
  const stepTo = (delta: number) => {
    const next = Math.max(from, Math.min(max, to + delta))
    if (next !== to) onChange(from, next)
  }
  return (
    <div className="pricerange">
      <div className="pricerange__values">
        <div className="pricerange__row">
          <span className="pricerange__caption">{captionMin}</span>
          <div className="pricerange__stepper">
            <button type="button" className="pricerange__step" onClick={() => stepFrom(-step)} aria-label={`${labelMin} -`} disabled={from <= min}>−</button>
            <span className="pricerange__value">{from} lei</span>
            <button type="button" className="pricerange__step" onClick={() => stepFrom(step)} aria-label={`${labelMin} +`} disabled={from + step > to}>+</button>
          </div>
        </div>
        <div className="pricerange__row">
          <span className="pricerange__caption">{captionMax}</span>
          <div className="pricerange__stepper">
            <button type="button" className="pricerange__step" onClick={() => stepTo(-step)} aria-label={`${labelMax} -`} disabled={to - step < from}>−</button>
            <span className="pricerange__value">{to >= max ? `${max}+ lei` : `${to} lei`}</span>
            <button type="button" className="pricerange__step" onClick={() => stepTo(step)} aria-label={`${labelMax} +`} disabled={to >= max}>+</button>
          </div>
        </div>
      </div>
      <div className="pricerange__track" style={trackStyle}>
        <input
          type="range"
          aria-label={labelMin}
          min={min}
          max={max}
          step={step}
          value={from}
          onChange={(e) => {
            const next = Math.min(Number(e.target.value), to)
            onChange(next, to)
          }}
        />
        <input
          type="range"
          aria-label={labelMax}
          min={min}
          max={max}
          step={step}
          value={to}
          onChange={(e) => {
            const next = Math.max(Number(e.target.value), from)
            onChange(from, next)
          }}
        />
      </div>
    </div>
  )
}
