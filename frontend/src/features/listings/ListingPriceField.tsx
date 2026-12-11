import { useEffect, useRef, useState, type ChangeEvent, type ReactNode } from 'react'
import { ApiError } from '../../api/errors'
import { api } from '../../api/client'
import { formatRon } from '../../i18n/format'
import { Button, TextField } from '../../app/ui'
import { placeListingError, type FieldErrors } from './errors'
import type { Category, Condition, SuggestPriceResponse } from './types'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

// MAE (lei) of the price regression model, used for the ± margin around the
// suggested price. No API endpoint exposes the model metadata, so the value
// lives here as a single constant — refresh it when the model is retrained.
// Source: ml/models/price-regression.json (testMetrics.mae), rounded to whole lei.
const PRICE_MAE_LEI = 269

const PRICE_SUGGESTION_DEBOUNCE_MS = 300

function priceRange(suggestion: number): { low: number; high: number } {
  return {
    low: Math.max(0, Math.round(suggestion - PRICE_MAE_LEI)),
    high: Math.max(0, Math.round(suggestion + PRICE_MAE_LEI)),
  }
}

interface Props {
  price: string
  onPriceChange: (value: string) => void
  fieldErrors: FieldErrors
  title: string
  description: string
  category: Category | null
  condition: Condition | null
  showSuggestions?: boolean
}

export function ListingPriceField({
  price,
  onPriceChange,
  fieldErrors,
  title,
  description,
  category,
  condition,
  showSuggestions = false,
}: Props): ReactNode {
  const t = useT()
  const [suggestedPrice, setSuggestedPrice] = useState<number | null>(null)
  const [suggesting, setSuggesting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  // Latest title/description, read by the debounced auto-suggest without
  // re-triggering it on every keystroke.
  const titleRef = useRef(title)
  titleRef.current = title
  const descriptionRef = useRef(description)
  descriptionRef.current = description
  const requestRef = useRef<AbortController | null>(null)

  async function runSuggestion(categoryKey: Category, conditionValue: Condition): Promise<void> {
    const trimmedTitle = titleRef.current.trim()
    if (trimmedTitle.length === 0) return
    const trimmedDescription = descriptionRef.current.trim()

    requestRef.current?.abort()
    const controller = new AbortController()
    requestRef.current = controller

    setError(null)
    setSuggesting(true)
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
        setError(placeListingError(err).form ?? err.message)
      } else {
        setError(translate('listingForm.priceSuggestionFailed'))
      }
    } finally {
      if (requestRef.current === controller) {
        setSuggesting(false)
        requestRef.current = null
      }
    }
  }

  // Auto-suggest when category or condition changes (once both are chosen). Debounced so a run of
  // changes only triggers the last one; the AbortController in runSuggestion cancels any in-flight request.
  useEffect(() => {
    if (!showSuggestions || category === null || condition === null) return
    const timer = setTimeout(() => {
      void runSuggestion(category, condition)
    }, PRICE_SUGGESTION_DEBOUNCE_MS)
    return () => {
      clearTimeout(timer)
    }
    // runSuggestion reads title/description from refs, so it doesn't need to be a dep.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [showSuggestions, category, condition])

  const titleReady = title.trim().length > 0
  const canSuggest = titleReady && category !== null && condition !== null
  const range = suggestedPrice !== null ? priceRange(suggestedPrice) : null

  return (
    <>
      <TextField
        label={t('listingForm.price')}
        type="number"
        inputMode="decimal"
        step="0.01"
        min="0"
        value={price}
        onChange={(e: ChangeEvent<HTMLInputElement>) => onPriceChange(e.target.value)}
        error={fieldErrors.price}
        required
      />

      {showSuggestions && (
        <>
          <div className="listings-form__suggestion">
            <span>{rangeText(range, suggestedPrice, error, t)}</span>
            <div style={{ display: 'flex', gap: 8 }}>
              {suggestedPrice !== null && (
                <Button
                  type="button"
                  variant="secondary"
                  size="sm"
                  onClick={() => onPriceChange(String(suggestedPrice))}
                >
                  {t('listingForm.usePrice', { price: formatRon(suggestedPrice) })}
                </Button>
              )}
              <Button
                type="button"
                variant="ghost"
                size="sm"
                disabled={!canSuggest || suggesting}
                loading={suggesting}
                onClick={() => {
                  if (category !== null && condition !== null) void runSuggestion(category, condition)
                }}
              >
                {t('listingForm.suggestPrice')}
              </Button>
            </div>
          </div>
          <span className="field__hint">{t('listingForm.estimateHint')}</span>
        </>
      )}
    </>
  )
}

function rangeText(
  range: { low: number; high: number } | null,
  suggestedPrice: number | null,
  error: string | null,
  t: ReturnType<typeof useT>,
): string {
  if (range !== null && suggestedPrice !== null) {
    return t('listingForm.priceRange', { low: formatRon(range.low), high: formatRon(range.high) })
  }
  return error ?? t('listingForm.noSuggestion')
}
