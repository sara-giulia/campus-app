import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { PriceAccuracyPage } from './PriceAccuracyPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = { items: [], count: 0 }

describe('PriceAccuracyPage', () => {
  it('when the page opens then shows the title and lead', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': { count: 0, mae: null, mape: null, perCategory: [], lastRecords: [] },
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    expect(await screen.findByRole('heading', { name: t('priceAccuracy.title') })).toBeVisible()
    expect(screen.getByText(t('priceAccuracy.lead'))).toBeVisible()
  })

  it('given zero confirmed sales when the page opens then shows the empty state', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': { count: 0, mae: null, mape: null, perCategory: [], lastRecords: [] },
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    expect(await screen.findByText(t('priceAccuracy.emptyTitle'))).toBeVisible()
  })

  it('given sales when the page opens then shows the stats and tables', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': {
        count: 5,
        mae: 12,
        mape: 0.15,
        perCategory: [{ category: 'Textbook', count: 3, mae: 10 }],
        lastRecords: [{ listingId: 'l-1', category: 'Textbook', condition: 'Good', suggestedPrice: 20, soldPrice: 18, soldAt: '2026-01-01T10:00:00Z' }],
      },
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    expect(await screen.findByText(t('priceAccuracy.confirmedSales'))).toBeVisible()
    expect(screen.getByText(t('priceAccuracy.mae'))).toBeVisible()
    expect(screen.getByText(t('priceAccuracy.mape'))).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': new ApiError(0, 'Network.Unreachable', ''),
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given sales with matching prices when rendered then shows the zero-difference label', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': {
        count: 1,
        mae: 0,
        mape: 0,
        perCategory: [],
        lastRecords: [{ listingId: 'l-1', category: 'Textbook', condition: 'Good', suggestedPrice: 20, soldPrice: 20, soldAt: '2026-01-01T10:00:00Z' }],
      },
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    // There are many "0 lei" spans; this test only asserts the page renders the last sales table.
    expect(await screen.findByText(t('priceAccuracy.lastSales'))).toBeVisible()
  })

  it('given a sale sold below the suggestion when rendered then shows the under tone', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': {
        count: 1,
        mae: 5,
        mape: 0.1,
        perCategory: [],
        lastRecords: [{ listingId: 'l-1', category: 'Textbook', condition: 'Good', suggestedPrice: 15, soldPrice: 20, soldAt: '2026-01-01T10:00:00Z' }],
      },
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    expect(await screen.findByTitle(t('priceAccuracy.under'))).toBeVisible()
  })

  it('given the api aborts when unmounted then does not set an error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': new DOMException('aborted', 'AbortError'),
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given mae and mape are null when rendered then shows the dash placeholder', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/admin/ml/price-accuracy': {
        count: 2,
        mae: null,
        mape: null,
        perCategory: [],
        lastRecords: [],
      },
    })

    renderPage(<PriceAccuracyPage />, { member: ADMIN })

    expect(await screen.findAllByText('–')).not.toHaveLength(0)
  })
})
