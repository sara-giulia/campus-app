import { useEffect, useId, useRef, useState, type ChangeEvent, type FormEvent, type ReactNode } from 'react'
import { ApiError } from '../../api/errors'
import { api } from '../../api/client'
import { formatRon } from '../../i18n/format'
import type { TKey } from '../../i18n/ro'
import { Alert, Button, ButtonLink, TextField } from '../../app/ui'
import { categoryName, useCategories } from './categories'
import type { PhotoEntry } from './photoEntries'
import { PhotoPicker } from './PhotoPicker'
import { usePhotoCategorySuggestion } from './usePhotoCategorySuggestion'
import { placeListingError, type FieldErrors } from './errors'
import { PickupLocationSection } from '../pickup-points/PickupLocationSection'
import {
  CONDITIONS,
  CONDITION_LABELS,
  type Category,
  type Condition,
  type CustomPickup,
  type SuggestCategoryResponse,
  type SuggestPriceResponse,
} from './types'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

export interface ListingFormValues {
  title: string
  description: string | null
  // Null when left empty: allowed only while the listing is a draft ("Salvează ca ciornă").
  category: Category | null
  condition: Condition | null
  price: number | null
  // The pickup point id the seller picked; null when none is chosen or when a custom address is set.
  pickupPointId: string | null
  // The seller-chosen handoff address, used when no pickup point fits; null otherwise.
  customPickup: CustomPickup | null
  // The category the suggestion showed to the seller (not the chosen one), only when one was shown.
  suggestedCategory?: Category
}

// What a submit button asks for: "save" keeps (or makes) the listing as it is, "publish" also publishes it.
export type ListingFormIntent = 'save' | 'publish'

// What a button checks before it sends the form: 'title' only needs the title (saving a draft),
// 'all' also needs category, condition and price (publishing, or saving a listing that is already published).
export type ListingFormRequires = 'title' | 'all'

export interface ListingFormAction {
  intent: ListingFormIntent
  label: TKey
  submittingLabel: TKey
  requires: ListingFormRequires
}

export type ListingFormSubmitResult =
  | { ok: true }
  | { ok: false; fieldErrors?: FieldErrors; formError?: string | null }

export interface ListingFormInitialValues {
  title?: string
  description?: string
  category?: Category
  condition?: Condition
  price?: string
  pickupPointId?: string | null
  customPickup?: CustomPickup | null
}

interface ListingFormProps {
  initialValues?: ListingFormInitialValues
  onSubmit: (values: ListingFormValues, intent: ListingFormIntent) => Promise<ListingFormSubmitResult>
  // The buttons, the last one is the main one.
  actions: ListingFormAction[]
  photos: PhotoEntry[]
  onPhotosChange: (photos: PhotoEntry[]) => void
  showSuggestions?: boolean
  cancelTo?: string
  cancelLabel?: string
}

// MAE (lei) of the price regression model, used for the ± margin around the
// suggested price. No API endpoint exposes the model metadata, so the value
// lives here as a single constant — refresh it when the model is retrained.
// Source: ml/models/price-regression.json (testMetrics.mae), rounded to whole lei.
const PRICE_MAE_LEI = 269

const PRICE_SUGGESTION_DEBOUNCE_MS = 300

// null: the field is empty; NaN: something was typed that is not a number.
function parsePrice(input: string): number | null {
  if (input.trim() === '') return null
  const value = Number(input.replace(',', '.'))
  return Number.isFinite(value) ? value : Number.NaN
}

function priceRange(suggestion: number): { low: number; high: number } {
  return {
    low: Math.max(0, Math.round(suggestion - PRICE_MAE_LEI)),
    high: Math.max(0, Math.round(suggestion + PRICE_MAE_LEI)),
  }
}

export function ListingForm({
  initialValues,
  onSubmit,
  actions,
  photos,
  onPhotosChange,
  showSuggestions = false,
  cancelTo,
  cancelLabel,
}: ListingFormProps): ReactNode {
  const t = useT()
  const [title, setTitle] = useState(initialValues?.title ?? '')
  const [description, setDescription] = useState(initialValues?.description ?? '')
  // null until the user picks one: both are required.
  const [category, setCategory] = useState<Category | null>(initialValues?.category ?? null)
  const [condition, setCondition] = useState<Condition | null>(initialValues?.condition ?? null)
  const [price, setPrice] = useState(initialValues?.price ?? '')
  const [pickupPointId, setPickupPointId] = useState<string | null>(initialValues?.pickupPointId ?? null)
  const [customPickup, setCustomPickup] = useState<CustomPickup | null>(initialValues?.customPickup ?? null)

  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState<ListingFormIntent | null>(null)

  const [suggestedPrice, setSuggestedPrice] = useState<number | null>(null)
  const [suggestingPrice, setSuggestingPrice] = useState(false)
  const [priceSuggestionError, setPriceSuggestionError] = useState<string | null>(null)

  const [suggestedCategory, setSuggestedCategory] = useState<{ category: Category | null; confidence: number } | null>(null)
  const [suggestingCategory, setSuggestingCategory] = useState(false)
  const [categorySuggestionError, setCategorySuggestionError] = useState<string | null>(null)

  // Only the active categories can be chosen. When editing a listing that is already in a deactivated
  // category, that one category stays in the list as the current value, so the form still works;
  // other listings cannot be moved into it, because it is not offered to them.
  const { categories, labelOf } = useCategories()
  const currentCategory = initialValues?.category
  const categoryOptions = categories.filter((c) => c.isActive || c.key === currentCategory)
  const canUseCategory = (key: Category) => categoryOptions.some((c) => c.key === key)

  const descriptionId = useId()
  const categoryId = useId()
  const conditionId = useId()

  // Latest title/description, read by the debounced auto-suggest without
  // re-triggering it on every keystroke.
  const titleRef = useRef(title)
  titleRef.current = title
  const descriptionRef = useRef(description)
  descriptionRef.current = description
  const priceRequestRef = useRef<AbortController | null>(null)

  async function runPriceSuggestion(categoryKey: Category, conditionValue: Condition): Promise<void> {
    const trimmedTitle = titleRef.current.trim()
    if (trimmedTitle.length === 0) return
    const trimmedDescription = descriptionRef.current.trim()

    priceRequestRef.current?.abort()
    const controller = new AbortController()
    priceRequestRef.current = controller

    setPriceSuggestionError(null)
    setSuggestingPrice(true)
    try {
      const data = await api.post<SuggestPriceResponse>(
        '/listings/price-suggestion',
        {
          title: trimmedTitle,
          category: categoryKey,
          condition: conditionValue,
          description: trimmedDescription === '' ? null : trimmedDescription,
        },
        { signal: controller.signal },
      )
      if (controller.signal.aborted) return
      setSuggestedPrice(data.suggestedPrice)
    } catch (err) {
      if (controller.signal.aborted) return
      if (err instanceof DOMException && err.name === 'AbortError') return
      if (err instanceof ApiError) {
        setPriceSuggestionError(placeListingError(err).form ?? err.message)
      } else {
        setPriceSuggestionError(translate('listingForm.priceSuggestionFailed'))
      }
    } finally {
      if (priceRequestRef.current === controller) {
        setSuggestingPrice(false)
        priceRequestRef.current = null
      }
    }
  }

  // Auto-suggest when category or condition changes (once both are chosen). Debounced so a run of changes only triggers the last one; the
  // AbortController in runPriceSuggestion cancels any in-flight request.
  useEffect(() => {
    if (!showSuggestions || category === null || condition === null) return
    const timer = setTimeout(() => {
      void runPriceSuggestion(category, condition)
    }, PRICE_SUGGESTION_DEBOUNCE_MS)
    return () => {
      clearTimeout(timer)
    }
    // runPriceSuggestion reads title/description from refs, so it doesn't need to be a dep.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [showSuggestions, category, condition])

  const photoCategory = usePhotoCategorySuggestion(photos, showSuggestions)

  function applyCategory(key: Category) {
    setCategory(key)
    setFieldErrors((prev) => ({ ...prev, category: undefined }))
  }

  function describeSuggestion(suggestion: SuggestCategoryResponse): string {
    if (suggestion.category === null)
      return t('listingForm.noSureCategory', { percent: (suggestion.confidence * 100).toFixed(0) })
    const name = canUseCategory(suggestion.category)
      ? labelOf(suggestion.category)
      : t('listingForm.inactive', { name: labelOf(suggestion.category) })
    return t('listingForm.categoryConfidence', { name, percent: (suggestion.confidence * 100).toFixed(0) })
  }

  function categoryButton(suggestion: SuggestCategoryResponse | null | undefined) {
    const key = suggestion?.category
    if (!key || !canUseCategory(key)) return null
    return (
      <Button type="button" variant="secondary" size="sm" onClick={() => applyCategory(key)}>
        {t('listingForm.useCategory', { name: labelOf(key) })}
      </Button>
    )
  }

  async function handleSuggestCategory() {
    setCategorySuggestionError(null)
    setSuggestingCategory(true)
    try {
      const data = await api.post<SuggestCategoryResponse>('/listings/category-suggestion', {
        title: title.trim(),
        description: description.trim() === '' ? null : description.trim(),
      })
      setSuggestedCategory({ category: data.category, confidence: data.confidence })
    } catch (err) {
      if (err instanceof ApiError) {
        setCategorySuggestionError(placeListingError(err).form ?? err.message)
      } else {
        setCategorySuggestionError(translate('listingForm.categorySuggestionFailed'))
      }
    } finally {
      setSuggestingCategory(false)
    }
  }

  async function submit({ intent, requires }: ListingFormAction) {
    setFieldErrors({})
    setFormError(null)

    // A draft needs only the title; publishing (or a listing that is already published) needs everything.
    // A price that was typed must be a valid number either way.
    const errors: FieldErrors = {}
    if (title.trim() === '') errors.title = t('listings.error.TitleEmpty')
    const priceValue = parsePrice(price)
    if (priceValue !== null && Number.isNaN(priceValue)) errors.price = t('listings.error.Money')
    if (requires === 'all') {
      if (category === null) errors.category = t('listings.error.CategoryRequired')
      if (condition === null) errors.condition = t('listings.error.ConditionRequired')
      if (priceValue === null) errors.price = t('listings.error.PriceRequired')
    }
    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      // Also next to the buttons: the fields can be far above them (photos, map), and a click that
      // seems to do nothing made sellers think their draft was saved.
      setFormError(t('listingForm.fixFields'))
      return
    }

    setSubmitting(intent)
    const result = await onSubmit(
      {
        title: title.trim(),
        description: description.trim() === '' ? null : description.trim(),
        category,
        condition,
        price: priceValue,
        pickupPointId,
        customPickup,
        ...(suggestedCategory?.category ? { suggestedCategory: suggestedCategory.category } : {}),
      },
      intent,
    )
    // On success the page navigates away; on failure the form stays, with the photos it has.
    if (!result.ok) {
      setFieldErrors(result.fieldErrors ?? {})
      setFormError(result.formError ?? null)
    }
    setSubmitting(null)
  }

  const titleReady = title.trim().length > 0
  const canSuggestPrice = titleReady && category !== null && condition !== null
  const canSuggestCategory = titleReady

  const suggestionRange = suggestedPrice !== null ? priceRange(suggestedPrice) : null

  return (
    <form onSubmit={(e: FormEvent<HTMLFormElement>) => { e.preventDefault() }} className="listings-form" noValidate>
      <TextField
        label={t('listingForm.title')}
        value={title}
        onChange={(e: ChangeEvent<HTMLInputElement>) => setTitle(e.target.value)}
        error={fieldErrors.title}
        maxLength={100}
        required
        autoFocus
      />

      <div className={fieldErrors.description ? 'field field--error' : 'field'}>
        <label className="field__label" htmlFor={descriptionId}>{t('listingForm.description')}</label>
        <textarea
          id={descriptionId}
          className="listings-form__textarea"
          value={description}
          onChange={(e: ChangeEvent<HTMLTextAreaElement>) => setDescription(e.target.value)}
          maxLength={1000}
          aria-invalid={fieldErrors.description ? true : undefined}
          aria-describedby={fieldErrors.description ? `${descriptionId}-error` : undefined}
        />
        {!fieldErrors.description && <span className="field__hint">{t('listingForm.descriptionHint')}</span>}
        {fieldErrors.description && (
          <span id={`${descriptionId}-error`} className="field__error">
            {fieldErrors.description}
          </span>
        )}
      </div>

      <div className="listings-form__row">
        <div className={fieldErrors.category ? 'field field--error' : 'field'}>
          <label className="field__label" htmlFor={categoryId}>{t('listingForm.category')}</label>
          <select
            id={categoryId}
            className="listings-form__select"
            value={category ?? ''}
            onChange={(e: ChangeEvent<HTMLSelectElement>) => {
              setCategory(e.target.value as Category)
              setFieldErrors((prev) => ({ ...prev, category: undefined }))
            }}
            aria-invalid={fieldErrors.category ? true : undefined}
            required
          >
            <option value="" disabled>
              {t('listingForm.chooseCategory')}
            </option>
            {categoryOptions.map((c) => (
              <option key={c.key} value={c.key}>
                {c.isActive ? categoryName(c) : t('listingForm.inactive', { name: categoryName(c) })}
              </option>
            ))}
          </select>
          {fieldErrors.category && <span className="field__error">{fieldErrors.category}</span>}
        </div>

        <div className={fieldErrors.condition ? 'field field--error' : 'field'}>
          <label className="field__label" htmlFor={conditionId}>{t('listingForm.condition')}</label>
          <select
            id={conditionId}
            className="listings-form__select"
            value={condition ?? ''}
            onChange={(e: ChangeEvent<HTMLSelectElement>) => {
              setCondition(e.target.value as Condition)
              setFieldErrors((prev) => ({ ...prev, condition: undefined }))
            }}
            aria-invalid={fieldErrors.condition ? true : undefined}
            required
          >
            <option value="" disabled>
              {t('listingForm.chooseCondition')}
            </option>
            {CONDITIONS.map((c) => (
              <option key={c} value={c}>
                {CONDITION_LABELS[c]}
              </option>
            ))}
          </select>
          {fieldErrors.condition && <span className="field__error">{fieldErrors.condition}</span>}
        </div>
      </div>

      <TextField
        label={t('listingForm.price')}
        type="number"
        inputMode="decimal"
        step="0.01"
        min="0"
        value={price}
        onChange={(e: ChangeEvent<HTMLInputElement>) => setPrice(e.target.value)}
        error={fieldErrors.price}
        required
      />

      <PhotoPicker photos={photos} onChange={onPhotosChange} disabled={submitting !== null} />

      <PickupLocationSection
        pickupPointId={pickupPointId}
        customPickup={customPickup}
        onChange={(next) => {
          setPickupPointId(next.pickupPointId)
          setCustomPickup(next.customPickup)
        }}
      />

      {showSuggestions && (
        <div className="listings-form__suggestions">
          <div className="listings-form__suggestion">
            <span>
              {suggestionRange !== null && suggestedPrice !== null
                ? t('listingForm.priceRange', { low: formatRon(suggestionRange.low), high: formatRon(suggestionRange.high) })
                : priceSuggestionError
                  ? priceSuggestionError
                  : t('listingForm.noSuggestion')}
            </span>
            <div style={{ display: 'flex', gap: 8 }}>
              {suggestedPrice !== null && (
                <Button
                  type="button"
                  variant="secondary"
                  size="sm"
                  onClick={() => {
                    setPrice(String(suggestedPrice))
                  }}
                >
                  {t('listingForm.usePrice', { price: formatRon(suggestedPrice) })}
                </Button>
              )}
              <Button
                type="button"
                variant="ghost"
                size="sm"
                disabled={!canSuggestPrice || suggestingPrice}
                loading={suggestingPrice}
                onClick={() => {
                  if (category !== null && condition !== null) void runPriceSuggestion(category, condition)
                }}
              >
                {t('listingForm.suggestPrice')}
              </Button>
            </div>
          </div>
          <span className="field__hint">{t('listingForm.estimateHint')}</span>

          <div className="listings-form__suggestion">
            <span className="listings-form__suggestion-label">{t('listingForm.categorySuggestion')}</span>
            <span>
              {suggestedCategory ? describeSuggestion(suggestedCategory) : categorySuggestionError ?? t('listingForm.noSuggestion')}
            </span>
            <div style={{ display: 'flex', gap: 8 }}>
              {categoryButton(suggestedCategory)}
              <Button
                type="button"
                variant="ghost"
                size="sm"
                disabled={!canSuggestCategory || suggestingCategory}
                loading={suggestingCategory}
                onClick={() => {
                  void handleSuggestCategory()
                }}
              >
                {t('listingForm.suggestCategory')}
              </Button>
            </div>
          </div>

          {photoCategory.status !== 'idle' && (
            <div className="listings-form__suggestion">
              <span className="listings-form__suggestion-label">{t('listingForm.photoCategorySuggestion')}</span>
              <span>
                {photoCategory.status === 'loading' && t('listingForm.photoCategoryLoading')}
                {photoCategory.status === 'done' && describeSuggestion(photoCategory.suggestion)}
                {photoCategory.status === 'error' && photoCategory.message}
              </span>
              {photoCategory.status === 'done' && categoryButton(photoCategory.suggestion)}
            </div>
          )}
        </div>
      )}

      {formError && <Alert tone="error">{formError}</Alert>}

      <div className="listings-form__actions">
        {cancelTo && (
          <ButtonLink to={cancelTo} variant="secondary">
            {cancelLabel ?? t('listingForm.cancel')}
          </ButtonLink>
        )}
        {actions.map((action, index) => (
          <Button
            key={action.intent}
            variant={index === actions.length - 1 ? 'primary' : 'secondary'}
            loading={submitting === action.intent}
            disabled={submitting !== null}
            onClick={() => {
              void submit(action)
            }}
          >
            {submitting === action.intent ? t(action.submittingLabel) : t(action.label)}
          </Button>
        ))}
      </div>
    </form>
  )
}
