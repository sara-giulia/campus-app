import { act, screen } from '@testing-library/react'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { formatRon } from '../../i18n/format'
import { answer, pending } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ListingPriceField } from './ListingPriceField'
import type { Category, Condition, SuggestPriceResponse } from './types'
import type { FieldErrors } from './errors'

vi.mock('../../api/client', () => import('../../test/apiClient'))

// The component's local debounce (not exported, see ListingPriceField.tsx).
const DEBOUNCE_MS = 300

interface OpenOptions {
  price?: string
  fieldErrors?: FieldErrors
  title?: string
  description?: string
  category?: Category | null
  condition?: Condition | null
  showSuggestions?: boolean
  fakeTimers?: boolean
}

function openField(options: OpenOptions = {}) {
  const onPriceChange = vi.fn<(value: string) => void>()
  const rendered = renderPage(
    <ListingPriceField
      price={options.price ?? ''}
      onPriceChange={onPriceChange}
      fieldErrors={options.fieldErrors ?? {}}
      title={options.title ?? ''}
      description={options.description ?? ''}
      category={options.category ?? null}
      condition={options.condition ?? null}
      showSuggestions={options.showSuggestions}
    />,
    { fakeTimers: options.fakeTimers },
  )
  return { ...rendered, onPriceChange }
}

async function advanceDebounce() {
  await act(async () => {
    await vi.advanceTimersByTimeAsync(DEBOUNCE_MS)
  })
}

describe('ListingPriceField', () => {
  it('given a price when the field opens then shows it in the input', () => {
    openField({ price: '42' })

    expect(screen.getByRole('spinbutton', { name: t('listingForm.price') })).toHaveValue(42)
  })

  it('given a field error when the field opens then shows it under the input', () => {
    openField({ fieldErrors: { price: t('listings.error.Money') } })

    expect(screen.getByRole('spinbutton', { name: t('listingForm.price') })).toHaveAccessibleDescription(t('listings.error.Money'))
  })

  it('given the price is empty when the seller types a digit then sends it up', async () => {
    const { user, onPriceChange } = openField()

    await user.type(screen.getByRole('spinbutton', { name: t('listingForm.price') }), '5')

    expect(onPriceChange).toHaveBeenCalledWith('5')
  })

  it('given no showSuggestions when the field opens then shows no suggestion panel', () => {
    openField()

    expect(screen.queryByRole('button', { name: t('listingForm.suggestPrice') })).not.toBeInTheDocument()
    expect(screen.queryByText(t('listingForm.estimateHint'))).not.toBeInTheDocument()
  })

  it('given showSuggestions with an empty title when the panel opens then disables the suggest button and shows the no-suggestion text', () => {
    openField({ showSuggestions: true })

    expect(screen.getByRole('button', { name: t('listingForm.suggestPrice') })).toBeDisabled()
    expect(screen.getByText(t('listingForm.noSuggestion'))).toBeVisible()
    expect(screen.getByText(t('listingForm.estimateHint'))).toBeVisible()
  })

  it('given showSuggestions with a title but no condition when the panel opens then keeps the button disabled', () => {
    openField({ showSuggestions: true, title: 'Carte', category: 'Textbook' })

    expect(screen.getByRole('button', { name: t('listingForm.suggestPrice') })).toBeDisabled()
  })

  it('given a title, category and condition when the seller asks for a suggestion then shows the price range', async () => {
    const response: SuggestPriceResponse = { suggestedPrice: 120 }
    answer('post', { '/listings/price-suggestion': response })
    const { user } = openField({ showSuggestions: true, title: 'Calculator', description: 'Folosit', category: 'Electronics', condition: 'Good' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    const low = formatRon(Math.max(0, Math.round(120 - 269)))
    const high = formatRon(Math.max(0, 120 + 269))
    expect(await screen.findByText(t('listingForm.priceRange', { low, high }))).toBeVisible()
  })

  it('given a suggested price when the seller uses it then sends the price up as a string', async () => {
    answer('post', { '/listings/price-suggestion': { suggestedPrice: 150 } })
    const { user, onPriceChange } = openField({ showSuggestions: true, title: 'Calculator', category: 'Electronics', condition: 'Good' })
    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    await user.click(await screen.findByRole('button', { name: t('listingForm.usePrice', { price: formatRon(150) }) }))

    expect(onPriceChange).toHaveBeenCalledWith('150')
  })

  it('given a mapped api error when the suggestion fails then shows the mapped form message', async () => {
    answer('post', { '/listings/price-suggestion': new ApiError(404, 'Listing.NotFound', 'gone') })
    const { user } = openField({ showSuggestions: true, title: 'Carte', category: 'Textbook', condition: 'New' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    expect(await screen.findByText(t('listings.error.NotFound'))).toBeVisible()
  })

  it('given a field-level api error when the suggestion fails then falls back to the api message', async () => {
    // Listing.TitleTooLong is placed on the title field, so placeListingError returns form=null.
    answer('post', { '/listings/price-suggestion': new ApiError(400, 'Listing.TitleTooLong', 'Title too long.') })
    const { user } = openField({ showSuggestions: true, title: 'Carte', category: 'Textbook', condition: 'New' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    expect(await screen.findByText('Title too long.')).toBeVisible()
  })

  it('given an unmapped api error when the suggestion fails then shows the api message', async () => {
    answer('post', { '/listings/price-suggestion': new ApiError(500, 'Server.Down', 'server down') })
    const { user } = openField({ showSuggestions: true, title: 'Carte', category: 'Textbook', condition: 'New' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    expect(await screen.findByText('server down')).toBeVisible()
  })

  it('given a crash when the suggestion fails then shows the fallback price-suggestion error', async () => {
    answer('post', { '/listings/price-suggestion': new TypeError('boom') })
    const { user } = openField({ showSuggestions: true, title: 'Carte', category: 'Textbook', condition: 'New' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    expect(await screen.findByText(t('listingForm.priceSuggestionFailed'))).toBeVisible()
  })

  it('given an abort rejection when the suggestion is cancelled then shows nothing new', async () => {
    const abort = new DOMException('cancelled', 'AbortError')
    vi.mocked(api.post).mockRejectedValueOnce(abort)
    const { user } = openField({ showSuggestions: true, title: 'Carte', category: 'Textbook', condition: 'New' })

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestPrice') }))

    expect(screen.getByText(t('listingForm.noSuggestion'))).toBeVisible()
    expect(screen.queryByText(t('listingForm.priceSuggestionFailed'))).not.toBeInTheDocument()
  })

  it('given a title, category and condition when the field auto-suggests then runs the debounced request and shows the range', async () => {
    answer('post', { '/listings/price-suggestion': { suggestedPrice: 200 } })

    openField({
      showSuggestions: true,
      title: 'Carte',
      category: 'Textbook',
      condition: 'Good',
      fakeTimers: true,
    })
    await advanceDebounce()

    const low = formatRon(Math.max(0, Math.round(200 - 269)))
    const high = formatRon(Math.max(0, 200 + 269))
    expect(await screen.findByText(t('listingForm.priceRange', { low, high }))).toBeVisible()
    expect(api.post).toHaveBeenCalledWith(
      '/listings/price-suggestion',
      { title: 'Carte', category: 'Textbook', condition: 'Good', description: null },
      expect.objectContaining({ signal: expect.any(AbortSignal) }),
    )
  })

  it('given an empty title when the auto-suggest runs then sends no request', async () => {
    vi.mocked(api.post).mockReturnValue(pending())

    openField({
      showSuggestions: true,
      title: '   ',
      category: 'Textbook',
      condition: 'Good',
      fakeTimers: true,
    })
    await advanceDebounce()

    expect(api.post).not.toHaveBeenCalled()
  })

  it('given an in-flight request when the seller changes the condition and the old one resolves then the old answer is ignored', async () => {
    let resolveFirst!: (value: SuggestPriceResponse) => void
    const firstPromise = new Promise<SuggestPriceResponse>((resolve) => {
      resolveFirst = resolve
    })
    vi.mocked(api.post)
      .mockReturnValueOnce(firstPromise)
      .mockResolvedValueOnce({ suggestedPrice: 500 } satisfies SuggestPriceResponse)

    function Wrapper() {
      const [condition, setCondition] = useState<Condition>('Good')
      return (
        <>
          <ListingPriceField
            price=""
            onPriceChange={() => {}}
            fieldErrors={{}}
            title="Carte"
            description=""
            category="Textbook"
            condition={condition}
            showSuggestions
          />
          <button type="button" onClick={() => setCondition('Worn')}>
            switch
          </button>
        </>
      )
    }
    const { user } = renderPage(<Wrapper />, { fakeTimers: true })
    await act(async () => {
      await vi.advanceTimersByTimeAsync(DEBOUNCE_MS)
    })
    await user.click(screen.getByRole('button', { name: 'switch' }))
    await act(async () => {
      await vi.advanceTimersByTimeAsync(DEBOUNCE_MS)
    })
    resolveFirst({ suggestedPrice: 50 })

    const low = formatRon(Math.max(0, Math.round(500 - 269)))
    const high = formatRon(Math.max(0, 500 + 269))
    expect(await screen.findByText(t('listingForm.priceRange', { low, high }))).toBeVisible()
    expect(screen.queryByText(t('listingForm.priceRange', { low: formatRon(0), high: formatRon(50 + 269) }))).not.toBeInTheDocument()
  })

  it('given an in-flight request when the seller changes the condition and the old one rejects then the old error is ignored', async () => {
    let rejectFirst!: (err: Error) => void
    const firstPromise = new Promise<SuggestPriceResponse>((_, reject) => {
      rejectFirst = reject
    })
    vi.mocked(api.post)
      .mockReturnValueOnce(firstPromise)
      .mockResolvedValueOnce({ suggestedPrice: 80 } satisfies SuggestPriceResponse)

    function Wrapper() {
      const [condition, setCondition] = useState<Condition>('Good')
      return (
        <>
          <ListingPriceField
            price=""
            onPriceChange={() => {}}
            fieldErrors={{}}
            title="Carte"
            description=""
            category="Textbook"
            condition={condition}
            showSuggestions
          />
          <button type="button" onClick={() => setCondition('Worn')}>
            switch
          </button>
        </>
      )
    }
    const { user } = renderPage(<Wrapper />, { fakeTimers: true })
    await act(async () => {
      await vi.advanceTimersByTimeAsync(DEBOUNCE_MS)
    })
    await user.click(screen.getByRole('button', { name: 'switch' }))
    await act(async () => {
      await vi.advanceTimersByTimeAsync(DEBOUNCE_MS)
    })
    rejectFirst(new TypeError('late'))

    const low = formatRon(Math.max(0, Math.round(80 - 269)))
    const high = formatRon(Math.max(0, 80 + 269))
    expect(await screen.findByText(t('listingForm.priceRange', { low, high }))).toBeVisible()
    expect(screen.queryByText(t('listingForm.priceSuggestionFailed'))).not.toBeInTheDocument()
  })
})
