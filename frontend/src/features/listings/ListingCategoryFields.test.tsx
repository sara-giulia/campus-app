import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import type { GetCategoriesResponse } from './categories'
import { ListingCategoryFields } from './ListingCategoryFields'
import type { Category, Condition, SuggestCategoryResponse } from './types'
import type { FieldErrors } from './errors'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES: GetCategoriesResponse = {
  items: [
    { key: 'Textbook', displayName: 'Manuale', description: null, isActive: true },
    { key: 'Electronics', displayName: 'Electronice', description: null, isActive: true },
    { key: 'Other', displayName: 'Vechi', description: null, isActive: false },
  ],
  count: 3,
}

interface OpenOptions {
  category?: Category | null
  condition?: Condition | null
  fieldErrors?: FieldErrors
  initialCategory?: Category
  title?: string
  description?: string
  showSuggestions?: boolean
}

async function openFields(options: OpenOptions = {}) {
  answer('get', { '/categories': CATEGORIES })
  const onCategorySelected = vi.fn<(key: Category) => void>()
  const onConditionSelected = vi.fn<(value: Condition) => void>()
  const onSuggestionShown = vi.fn<(key: Category | null) => void>()
  const rendered = renderPage(
    <ListingCategoryFields
      category={options.category ?? null}
      onCategorySelected={onCategorySelected}
      condition={options.condition ?? null}
      onConditionSelected={onConditionSelected}
      fieldErrors={options.fieldErrors ?? {}}
      initialCategory={options.initialCategory}
      title={options.title ?? ''}
      description={options.description ?? ''}
      showSuggestions={options.showSuggestions}
      onSuggestionShown={onSuggestionShown}
    />,
  )
  await screen.findByRole('option', { name: 'Electronice' })
  return { ...rendered, onCategorySelected, onConditionSelected, onSuggestionShown }
}

describe('ListingCategoryFields', () => {
  it('given no category when the fields open then the placeholder is selected', async () => {
    await openFields()

    expect(screen.getByRole('combobox', { name: t('listingForm.category') })).toHaveValue('')
    expect(screen.getByRole('combobox', { name: t('listingForm.condition') })).toHaveValue('')
  })

  it('given a category when the fields open then that one is selected', async () => {
    await openFields({ category: 'Electronics', condition: 'Good' })

    expect(screen.getByRole('combobox', { name: t('listingForm.category') })).toHaveValue('Electronics')
    expect(screen.getByRole('combobox', { name: t('listingForm.condition') })).toHaveValue('Good')
  })

  it('given the category field when the seller picks one then sends its key up', async () => {
    const { user, onCategorySelected } = await openFields()

    await user.selectOptions(screen.getByRole('combobox', { name: t('listingForm.category') }), 'Electronics')

    expect(onCategorySelected).toHaveBeenCalledWith('Electronics')
  })

  it('given the condition field when the seller picks one then sends its value up', async () => {
    const { user, onConditionSelected } = await openFields()

    await user.selectOptions(screen.getByRole('combobox', { name: t('listingForm.condition') }), 'Worn')

    expect(onConditionSelected).toHaveBeenCalledWith('Worn')
  })

  it('given a category error when the fields open then shows it under the category select', async () => {
    await openFields({ fieldErrors: { category: t('listings.error.CategoryRequired') } })

    expect(screen.getByText(t('listings.error.CategoryRequired'))).toBeVisible()
    expect(screen.getByRole('combobox', { name: t('listingForm.category') })).toHaveAttribute('aria-invalid', 'true')
  })

  it('given a condition error when the fields open then shows it under the condition select', async () => {
    await openFields({ fieldErrors: { condition: t('listings.error.ConditionRequired') } })

    expect(screen.getByText(t('listings.error.ConditionRequired'))).toBeVisible()
    expect(screen.getByRole('combobox', { name: t('listingForm.condition') })).toHaveAttribute('aria-invalid', 'true')
  })

  it('given an inactive initial category when the fields open then offers it with the inactive marker', async () => {
    await openFields({ initialCategory: 'Other' })

    expect(screen.getByRole('option', { name: t('listingForm.inactive', { name: 'Vechi' }) })).toBeInTheDocument()
  })

  it('given no showSuggestions when the fields open then shows no suggestion panel', async () => {
    await openFields()

    expect(screen.queryByText(t('listingForm.categorySuggestion'))).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: t('listingForm.suggestCategory') })).not.toBeInTheDocument()
  })

  it('given showSuggestions with an empty title when the panel opens then disables the suggest button', async () => {
    await openFields({ showSuggestions: true })

    expect(screen.getByRole('button', { name: t('listingForm.suggestCategory') })).toBeDisabled()
    expect(screen.getByText(t('listingForm.noSuggestion'))).toBeVisible()
  })

  it('given a title when the seller asks for a suggestion then shows the category name with its confidence', async () => {
    const response: SuggestCategoryResponse = { category: 'Electronics', confidence: 0.8 }
    answer('post', { '/listings/category-suggestion': response })
    const { user, onSuggestionShown } = await openFields({ showSuggestions: true, title: 'Calculator', description: 'Folosit' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    expect(await screen.findByText(t('listingForm.categoryConfidence', { name: 'Electronice', percent: '80' }))).toBeVisible()
    expect(onSuggestionShown).toHaveBeenCalledWith('Electronics')
  })

  it('given an active suggestion when the seller applies it then sends that key up', async () => {
    answer('post', { '/listings/category-suggestion': { category: 'Electronics', confidence: 0.9 } })
    const { user, onCategorySelected } = await openFields({ showSuggestions: true, title: 'Calculator' })
    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    await user.click(await screen.findByRole('button', { name: t('listingForm.useCategory', { name: 'Electronice' }) }))

    expect(onCategorySelected).toHaveBeenCalledWith('Electronics')
  })

  it('given a null-category suggestion when it comes back then shows the no-sure-category text', async () => {
    answer('post', { '/listings/category-suggestion': { category: null, confidence: 0.4 } })
    const { user } = await openFields({ showSuggestions: true, title: 'Ceva' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    expect(await screen.findByText(t('listingForm.noSureCategory', { percent: '40' }))).toBeVisible()
    expect(screen.queryByRole('button', { name: /listingForm\.useCategory/ })).not.toBeInTheDocument()
  })

  it('given an inactive suggested category when it comes back then wraps its name with the inactive marker and offers no apply button', async () => {
    answer('post', { '/listings/category-suggestion': { category: 'Other', confidence: 0.7 } })
    const { user } = await openFields({ showSuggestions: true, title: 'Ceva' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    const inactiveName = t('listingForm.inactive', { name: 'Vechi' })
    expect(await screen.findByText(t('listingForm.categoryConfidence', { name: inactiveName, percent: '70' }))).toBeVisible()
    expect(screen.queryByRole('button', { name: t('listingForm.useCategory', { name: inactiveName }) })).not.toBeInTheDocument()
  })

  it('given a mapped api error when the suggestion fails then shows the mapped form message', async () => {
    answer('post', { '/listings/category-suggestion': new ApiError(404, 'Listing.NotFound', 'gone') })
    const { user } = await openFields({ showSuggestions: true, title: 'Ceva' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    expect(await screen.findByText(t('listings.error.NotFound'))).toBeVisible()
  })

  it('given a field-level api error when the suggestion fails then falls back to the api message', async () => {
    // Listing.TitleTooLong is placed on the title field, so placeListingError returns form=null.
    answer('post', { '/listings/category-suggestion': new ApiError(400, 'Listing.TitleTooLong', 'Title too long.') })
    const { user } = await openFields({ showSuggestions: true, title: 'Ceva' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    expect(await screen.findByText('Title too long.')).toBeVisible()
  })

  it('given an unmapped api error when the suggestion fails then shows the api message', async () => {
    answer('post', { '/listings/category-suggestion': new ApiError(500, 'Something.Else', 'server down') })
    const { user } = await openFields({ showSuggestions: true, title: 'Ceva' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    expect(await screen.findByText('server down')).toBeVisible()
  })

  it('given a network crash when the suggestion fails then shows the fallback suggestion error', async () => {
    answer('post', { '/listings/category-suggestion': new TypeError('boom') })
    const { user } = await openFields({ showSuggestions: true, title: 'Ceva' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    expect(await screen.findByText(t('listingForm.categorySuggestionFailed'))).toBeVisible()
  })

  it('given a trimmed title and a blank description when the suggestion is asked then sends the trimmed title and null description', async () => {
    answer('post', { '/listings/category-suggestion': { category: 'Textbook', confidence: 0.5 } })
    const { user } = await openFields({ showSuggestions: true, title: '  Carte  ', description: '   ' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))

    await screen.findByText(t('listingForm.categoryConfidence', { name: 'Manuale', percent: '50' }))
    expect(api.post).toHaveBeenCalledWith('/listings/category-suggestion', { title: 'Carte', description: null })
  })
})
