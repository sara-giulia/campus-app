import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { renderPage, t } from '../../test/render'
import { ListingPriceField } from './ListingPriceField'
import type { Category, Condition, SuggestPriceResponse } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function render(overrides: Partial<React.ComponentProps<typeof ListingPriceField>> = {}, fakeTimers = false) {
  const onPriceChange = vi.fn()
  const defaults: React.ComponentProps<typeof ListingPriceField> = {
    price: '',
    onPriceChange,
    fieldErrors: {},
    title: 'Casio',
    description: 'desc',
    category: 'Electronics' as Category,
    condition: 'Good' as Condition,
    showSuggestions: true,
  }
  return { onPriceChange, ...renderPage(<ListingPriceField {...defaults} {...overrides} />, { fakeTimers }) }
}

describe('ListingPriceField', () => {
  it('given showSuggestions off when rendered then only the price input is shown', () => {
    render({ showSuggestions: false })

    expect(screen.getByLabelText(t('listingForm.price'))).toBeVisible()
    expect(screen.queryByRole('button', { name: t('listingForm.suggestPrice') })).toBeNull()
  })

  it('given typing a price when onChange fires then the parent gets the typed value', async () => {
    const { user, onPriceChange } = render({ showSuggestions: false })

    await user.type(screen.getByLabelText(t('listingForm.price')), '4')

    expect(onPriceChange).toHaveBeenCalledWith('4')
  })

  it('given fieldErrors.price when rendered then shows it', () => {
    render({ fieldErrors: { price: 'invalid' }, showSuggestions: false })

    expect(screen.getByText('invalid')).toBeVisible()
  })

  it('given no title when the manual suggest is clicked then the button is disabled', () => {
    render({ title: '', description: 'x' })

    expect(screen.getByRole('button', { name: t('listingForm.suggestPrice') })).toBeDisabled()
  })

  it('given a suggested price is set when the use-price button is clicked then it is applied', async () => {
    const response: SuggestPriceResponse = { suggestedPrice: 120 }
    vi.mocked(api.post).mockResolvedValue(response)
    const { user, onPriceChange } = render({ title: 'Casio' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))
    const applyBtn = await screen.findByRole('button', { name: t('listingForm.usePrice', { price: '120 RON' }) })
    await user.click(applyBtn)

    expect(onPriceChange).toHaveBeenCalledWith('120')
  })

  it('given the api rejects when suggesting then shows the error message', async () => {
    vi.mocked(api.post).mockRejectedValue(new ApiError(400, 'Listing.CategoryInactive', 'Inactive category'))
    const { user } = render({ title: 'Casio' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    expect(await screen.findByText(/Inactive|category/i)).toBeVisible()
  })

  it('given a non-api rejection when suggesting then shows the fallback message', async () => {
    vi.mocked(api.post).mockRejectedValue(new Error('x'))
    const { user } = render({ title: 'Casio' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    expect(await screen.findByText(t('listingForm.priceSuggestionFailed'))).toBeVisible()
  })

  it('given an abort of the suggest call when rendered then nothing is shown', async () => {
    const abort = new DOMException('aborted', 'AbortError')
    vi.mocked(api.post).mockRejectedValue(abort)
    const { user } = render({ title: 'Casio' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    // Fallback text remains.
    expect(await screen.findByText(t('listingForm.noSuggestion'))).toBeVisible()
  })
})
