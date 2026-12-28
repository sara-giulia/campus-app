import { useState, type FormEvent, type ReactNode } from 'react'
import { Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { kindLabel } from '../pickup-points/labels'
import type { PickupPoint } from '../pickup-points/types'
import { useCategories } from './categories'
import { PriceRangeSlider } from './PriceRangeSlider'
import { PRICE_MAX, PRICE_SORTS, PRICE_STEP, parsePrice, type BrowseFormState } from './browseForm'
import { SORT_LABELS } from './publicTypes'
import { CATEGORIES, CONDITIONS, CONDITION_LABELS } from './types'

type Props = {
  form: BrowseFormState
  onFormChange: (form: BrowseFormState) => void
  activePickupPoints: PickupPoint[]
  closestOn: boolean
  onClosestChange: (value: boolean) => void
  activeFilters: number
  onApply: (event: FormEvent<HTMLFormElement>) => void
  onReset: () => void
}

// The sidebar: category, price range, condition, pickup point (with "sort by closest" toggle)
// and order. On phones the whole sidebar is hidden behind a toggle button whose label counts
// the applied filters (from the address), so the viewer knows the filters are on without
// opening the panel.
export function BrowseFilters({ form, onFormChange, activePickupPoints, closestOn, onClosestChange, activeFilters, onApply, onReset }: Props) {
  const t = useT()
  const { labelOf } = useCategories()
  // Only for phones: the CSS shows the filters all the time on wider screens.
  const [filtersOpen, setFiltersOpen] = useState(false)

  function submit(event: FormEvent<HTMLFormElement>) {
    onApply(event)
    setFiltersOpen(false)
  }

  let toggleLabel = t('listings.browse.filtersShow')
  if (filtersOpen) toggleLabel = t('listings.browse.filtersClose')
  else if (activeFilters > 0) toggleLabel = t('listings.browse.filtersShowCount', { count: activeFilters })

  return (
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
      <form id="browse-filters" className={`browse__filters${filtersOpen ? ' browse__filters--open' : ''}`} onSubmit={submit}>
        <h2 className="browse__filters-title">{t('listings.browse.filters')}</h2>

        <fieldset className="browse__group">
          <legend className="browse__group-title">{t('listings.browse.category')}</legend>
          <SelectField label={t('listings.browse.category')} value={form.category} onChange={(v) => onFormChange({ ...form, category: v })}>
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
              onFormChange({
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
          <SelectField label={t('listings.browse.condition')} value={form.condition} onChange={(v) => onFormChange({ ...form, condition: v })}>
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
          <SelectField label={t('pickupPoints.browse.filterLabel')} value={form.pickupPointId} onChange={(v) => onFormChange({ ...form, pickupPointId: v })}>
            <option value="">{t('pickupPoints.browse.filterAll')}</option>
            {activePickupPoints.map((p) => (
              <option key={p.id} value={p.id}>
                {kindLabel(p.kind)} · {p.name}
              </option>
            ))}
          </SelectField>
          <label className="browse__closest">
            <input type="checkbox" checked={closestOn} onChange={(e) => onClosestChange(e.target.checked)} />
            <span>{t('pickupPoints.browse.sortClosest')}</span>
          </label>
        </fieldset>

        <fieldset className="browse__group">
          <legend className="browse__group-title">{t('listings.browse.verifiedSellers')}</legend>
          <label className="browse__closest">
            <input
              type="checkbox"
              checked={form.verifiedSellerOnly === 'true'}
              onChange={(e) => onFormChange({ ...form, verifiedSellerOnly: e.target.checked ? 'true' : '' })}
            />
            <span>{t('listings.browse.verifiedSellersLabel')}</span>
          </label>
        </fieldset>

        <fieldset className="browse__group">
          <legend className="browse__group-title">{t('listings.browse.order')}</legend>
          <SelectField label={t('listings.browse.order')} value={form.sort} onChange={(v) => onFormChange({ ...form, sort: v })}>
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
          <Button variant="ghost" onClick={onReset}>
            {t('listings.browse.reset')}
          </Button>
        </div>
      </form>
    </aside>
  )
}

function SelectField({ label, value, onChange, children }: { label: string; value: string; onChange: (value: string) => void; children: ReactNode }) {
  return (
    <label className="field">
      <select className="field__input browse__select" aria-label={label} value={value} onChange={(e) => onChange(e.target.value)}>
        {children}
      </select>
    </label>
  )
}
