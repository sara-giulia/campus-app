import { useId, useState, type ChangeEvent, type ReactNode } from 'react'
import { ApiError } from '../../api/errors'
import { api } from '../../api/client'
import { Button } from '../../app/ui'
import { categoryName, useCategories } from './categories'
import { placeListingError, type FieldErrors } from './errors'
import { CONDITIONS, CONDITION_LABELS, type Category, type Condition, type SuggestCategoryResponse } from './types'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

interface Props {
  category: Category | null
  onCategorySelected: (key: Category) => void
  condition: Condition | null
  onConditionSelected: (value: Condition) => void
  fieldErrors: FieldErrors
  initialCategory?: Category
  title: string
  description: string
  showSuggestions?: boolean
  onSuggestionShown?: (key: Category | null) => void
}

export function ListingCategoryFields({
  category,
  onCategorySelected,
  condition,
  onConditionSelected,
  fieldErrors,
  initialCategory,
  title,
  description,
  showSuggestions = false,
  onSuggestionShown,
}: Props): ReactNode {
  const t = useT()
  const categoryId = useId()
  const conditionId = useId()
  const { categories, labelOf } = useCategories()
  const categoryOptions = categories.filter((c) => c.isActive || c.key === initialCategory)
  const canUseCategory = (key: Category) => categoryOptions.some((c) => c.key === key)

  const [suggestion, setSuggestion] = useState<SuggestCategoryResponse | null>(null)
  const [suggesting, setSuggesting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function handleSuggest(): Promise<void> {
    setError(null)
    setSuggesting(true)
    try {
      const data = await api.post<SuggestCategoryResponse>('/listings/category-suggestion', {
        title: title.trim(),
        description: description.trim() === '' ? null : description.trim(),
      })
      setSuggestion({ category: data.category, confidence: data.confidence })
      onSuggestionShown?.(data.category)
    } catch (err) {
      if (err instanceof ApiError) {
        setError(placeListingError(err).form ?? err.message)
      } else {
        setError(translate('listingForm.categorySuggestionFailed'))
      }
    } finally {
      setSuggesting(false)
    }
  }

  function describe(sug: SuggestCategoryResponse): string {
    if (sug.category === null) return t('listingForm.noSureCategory', { percent: (sug.confidence * 100).toFixed(0) })
    const name = canUseCategory(sug.category) ? labelOf(sug.category) : t('listingForm.inactive', { name: labelOf(sug.category) })
    return t('listingForm.categoryConfidence', { name, percent: (sug.confidence * 100).toFixed(0) })
  }

  const suggestionText = suggestion ? describe(suggestion) : (error ?? t('listingForm.noSuggestion'))
  const suggestedKey: Category | null = suggestion?.category ?? null
  const canApply = suggestedKey !== null && canUseCategory(suggestedKey)
  const canSuggest = title.trim().length > 0

  return (
    <>
      <div className="listings-form__row">
        <div className={fieldErrors.category ? 'field field--error' : 'field'}>
          <label className="field__label" htmlFor={categoryId}>
            {t('listingForm.category')}
          </label>
          <select
            id={categoryId}
            className="listings-form__select"
            value={category ?? ''}
            onChange={(e: ChangeEvent<HTMLSelectElement>) => onCategorySelected(e.target.value as Category)}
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
          <label className="field__label" htmlFor={conditionId}>
            {t('listingForm.condition')}
          </label>
          <select
            id={conditionId}
            className="listings-form__select"
            value={condition ?? ''}
            onChange={(e: ChangeEvent<HTMLSelectElement>) => onConditionSelected(e.target.value as Condition)}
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

      {showSuggestions && (
        <div className="listings-form__suggestion">
          <span className="listings-form__suggestion-label">{t('listingForm.categorySuggestion')}</span>
          <span>{suggestionText}</span>
          <div style={{ display: 'flex', gap: 8 }}>
            {canApply && suggestedKey !== null && (
              <Button type="button" variant="secondary" size="sm" onClick={() => onCategorySelected(suggestedKey)}>
                {t('listingForm.useCategory', { name: labelOf(suggestedKey) })}
              </Button>
            )}
            <Button
              type="button"
              variant="ghost"
              size="sm"
              disabled={!canSuggest || suggesting}
              loading={suggesting}
              onClick={() => {
                void handleSuggest()
              }}
            >
              {t('listingForm.suggestCategory')}
            </Button>
          </div>
        </div>
      )}
    </>
  )
}
