import type { ReactNode } from 'react'
import { Button } from '../../app/ui'
import { useCategories } from './categories'
import type { PhotoEntry } from './photoEntries'
import { PhotoPicker } from './PhotoPicker'
import { usePhotoCategorySuggestion } from './usePhotoCategorySuggestion'
import type { Category, SuggestCategoryResponse } from './types'
import { useT } from '../../i18n/LanguageContext'

interface Props {
  photos: PhotoEntry[]
  onPhotosChange: (photos: PhotoEntry[]) => void
  disabled: boolean
  showSuggestions?: boolean
  initialCategory?: Category
  onCategoryApplied: (key: Category) => void
}

export function ListingGalleryField({
  photos,
  onPhotosChange,
  disabled,
  showSuggestions = false,
  initialCategory,
  onCategoryApplied,
}: Props): ReactNode {
  const t = useT()
  const { categories, labelOf } = useCategories()
  const categoryOptions = categories.filter((c) => c.isActive || c.key === initialCategory)
  const canUseCategory = (key: Category) => categoryOptions.some((c) => c.key === key)

  const photoCategory = usePhotoCategorySuggestion(photos, showSuggestions)

  function describe(sug: SuggestCategoryResponse): string {
    if (sug.category === null)
      return t('listingForm.noSureCategory', { percent: (sug.confidence * 100).toFixed(0) })
    const name = canUseCategory(sug.category)
      ? labelOf(sug.category)
      : t('listingForm.inactive', { name: labelOf(sug.category) })
    return t('listingForm.categoryConfidence', { name, percent: (sug.confidence * 100).toFixed(0) })
  }

  function applyButton(suggestion: SuggestCategoryResponse) {
    const key = suggestion.category
    if (!key || !canUseCategory(key)) return null
    return (
      <Button type="button" variant="secondary" size="sm" onClick={() => onCategoryApplied(key)}>
        {t('listingForm.useCategory', { name: labelOf(key) })}
      </Button>
    )
  }

  return (
    <>
      <PhotoPicker photos={photos} onChange={onPhotosChange} disabled={disabled} />

      {showSuggestions && photoCategory.status !== 'idle' && (
        <div className="listings-form__suggestion">
          <span className="listings-form__suggestion-label">{t('listingForm.photoCategorySuggestion')}</span>
          <span>
            {photoCategory.status === 'loading' && t('listingForm.photoCategoryLoading')}
            {photoCategory.status === 'done' && describe(photoCategory.suggestion)}
            {photoCategory.status === 'error' && photoCategory.message}
          </span>
          {photoCategory.status === 'done' && applyButton(photoCategory.suggestion)}
        </div>
      )}
    </>
  )
}
