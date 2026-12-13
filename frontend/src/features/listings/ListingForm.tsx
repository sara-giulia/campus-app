import { useRef, useState, type FormEvent, type ReactNode } from 'react'
import type { TKey } from '../../i18n/ro'
import type { PhotoEntry } from './photoEntries'
import { PickupLocationSection } from '../pickup-points/PickupLocationSection'
import type { Category, Condition, CustomPickup } from './types'
import { useT } from '../../i18n/LanguageContext'
import type { FieldErrors } from './errors'
import { ListingDetailsFields } from './ListingDetailsFields'
import { ListingCategoryFields } from './ListingCategoryFields'
import { ListingPriceField } from './ListingPriceField'
import { ListingGalleryField } from './ListingGalleryField'
import { ListingFormActions } from './ListingFormActions'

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

export type ListingFormSubmitResult = { ok: true } | { ok: false; fieldErrors?: FieldErrors; formError?: string | null }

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

// null: the field is empty; NaN: something was typed that is not a number.
function parsePrice(input: string): number | null {
  if (input.trim() === '') return null
  const value = Number(input.replace(',', '.'))
  return Number.isFinite(value) ? value : Number.NaN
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
  const [category, setCategory] = useState<Category | null>(initialValues?.category ?? null)
  const [condition, setCondition] = useState<Condition | null>(initialValues?.condition ?? null)
  const [price, setPrice] = useState(initialValues?.price ?? '')
  const [pickupPointId, setPickupPointId] = useState<string | null>(initialValues?.pickupPointId ?? null)
  const [customPickup, setCustomPickup] = useState<CustomPickup | null>(initialValues?.customPickup ?? null)

  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState<ListingFormIntent | null>(null)

  // Only the last category the text suggestion showed (not the photo suggestion); kept in a ref
  // because submit is the only reader and it doesn't need a re-render when the value changes.
  const suggestedCategoryRef = useRef<Category | null>(null)

  function applyCategory(key: Category) {
    setCategory(key)
    setFieldErrors((prev) => ({ ...prev, category: undefined }))
  }

  function applyCondition(value: Condition) {
    setCondition(value)
    setFieldErrors((prev) => ({ ...prev, condition: undefined }))
  }

  function collectErrors(requires: ListingFormRequires, priceValue: number | null): FieldErrors {
    const errors: FieldErrors = {}
    if (title.trim() === '') errors.title = t('listings.error.TitleEmpty')
    if (priceValue !== null && Number.isNaN(priceValue)) errors.price = t('listings.error.Money')
    if (requires === 'all') {
      if (category === null) errors.category = t('listings.error.CategoryRequired')
      if (condition === null) errors.condition = t('listings.error.ConditionRequired')
      if (priceValue === null) errors.price = t('listings.error.PriceRequired')
    }
    return errors
  }

  async function submit(action: ListingFormAction) {
    setFieldErrors({})
    setFormError(null)

    const priceValue = parsePrice(price)
    const errors = collectErrors(action.requires, priceValue)
    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      // Also next to the buttons: the fields can be far above them (photos, map), and a click that
      // seems to do nothing made sellers think their draft was saved.
      setFormError(t('listingForm.fixFields'))
      return
    }

    setSubmitting(action.intent)
    const suggested = suggestedCategoryRef.current
    const result = await onSubmit(
      {
        title: title.trim(),
        description: description.trim() === '' ? null : description.trim(),
        category,
        condition,
        price: priceValue,
        pickupPointId,
        customPickup,
        ...(suggested ? { suggestedCategory: suggested } : {}),
      },
      action.intent,
    )
    // On success the page navigates away; on failure the form stays, with the photos it has.
    if (!result.ok) {
      setFieldErrors(result.fieldErrors ?? {})
      setFormError(result.formError ?? null)
    }
    setSubmitting(null)
  }

  return (
    <form
      onSubmit={(e: FormEvent<HTMLFormElement>) => {
        e.preventDefault()
      }}
      className="listings-form"
      noValidate
    >
      <ListingDetailsFields title={title} onTitleChange={setTitle} description={description} onDescriptionChange={setDescription} fieldErrors={fieldErrors} />

      <ListingCategoryFields
        category={category}
        onCategorySelected={applyCategory}
        condition={condition}
        onConditionSelected={applyCondition}
        fieldErrors={fieldErrors}
        initialCategory={initialValues?.category}
        title={title}
        description={description}
        showSuggestions={showSuggestions}
        onSuggestionShown={(key) => {
          suggestedCategoryRef.current = key
        }}
      />

      <ListingPriceField
        price={price}
        onPriceChange={setPrice}
        fieldErrors={fieldErrors}
        title={title}
        description={description}
        category={category}
        condition={condition}
        showSuggestions={showSuggestions}
      />

      <ListingGalleryField
        photos={photos}
        onPhotosChange={onPhotosChange}
        disabled={submitting !== null}
        showSuggestions={showSuggestions}
        initialCategory={initialValues?.category}
        onCategoryApplied={applyCategory}
      />

      <PickupLocationSection
        pickupPointId={pickupPointId}
        customPickup={customPickup}
        onChange={(next) => {
          setPickupPointId(next.pickupPointId)
          setCustomPickup(next.customPickup)
        }}
      />

      <ListingFormActions
        actions={actions}
        submitting={submitting}
        onAction={(action) => {
          void submit(action)
        }}
        formError={formError}
        cancelTo={cancelTo}
        cancelLabel={cancelLabel}
      />
    </form>
  )
}
