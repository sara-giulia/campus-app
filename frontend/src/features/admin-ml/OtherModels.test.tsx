import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { OtherModels } from './OtherModels'
import type { GetMlModelsResponse, MlModelItem } from './modelTypes'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function model(overrides: Partial<MlModelItem> = {}): MlModelItem {
  return {
    key: 'PriceRegression',
    file: 'price.onnx',
    loaded: true,
    retrainable: false,
    algorithm: 'FastTree',
    trainedAt: '2026-01-01T10:00:00Z',
    metrics: [{ name: 'mae', value: 12 }],
    ...overrides,
  }
}

function listed(items: MlModelItem[]): GetMlModelsResponse {
  return { items }
}

describe('OtherModels', () => {
  it('when the page opens then shows the catalog title and lead', async () => {
    answer('get', { '/admin/ml/models': listed([]) })

    renderPage(<OtherModels />)

    expect(await screen.findByRole('heading', { name: t('models.catalog.title') })).toBeVisible()
    expect(screen.getByText(t('models.catalog.lead'))).toBeVisible()
  })

  it('given non-retrainable models when the page opens then lists each one', async () => {
    answer('get', { '/admin/ml/models': listed([model(), model({ key: 'SimilarListings', trainedAt: null, metrics: [] })]) })

    renderPage(<OtherModels />)

    expect(await screen.findByRole('heading', { name: t('models.catalog.name.PriceRegression') })).toBeVisible()
    expect(screen.getByRole('heading', { name: t('models.catalog.name.SimilarListings') })).toBeVisible()
  })

  it('given a retrainable model when the page opens then drops it from the list', async () => {
    answer('get', { '/admin/ml/models': listed([model({ retrainable: true, key: 'Category' }), model()]) })

    renderPage(<OtherModels />)

    await screen.findByRole('heading', { name: t('models.catalog.name.PriceRegression') })
    expect(screen.queryByRole('heading', { name: t('models.model.Category') })).not.toBeInTheDocument()
  })

  it('given a loaded model when rendered then shows the loaded badge', async () => {
    answer('get', { '/admin/ml/models': listed([model({ loaded: true })]) })

    renderPage(<OtherModels />)

    expect(await screen.findByText(t('models.catalog.loaded'))).toBeVisible()
  })

  it('given an unloaded model when rendered then shows the not loaded badge', async () => {
    answer('get', { '/admin/ml/models': listed([model({ loaded: false })]) })

    renderPage(<OtherModels />)

    expect(await screen.findByText(t('models.catalog.notLoaded'))).toBeVisible()
  })

  it('given no metadata when rendered then shows the no metadata note', async () => {
    answer('get', { '/admin/ml/models': listed([model({ trainedAt: null, metrics: [] })]) })

    renderPage(<OtherModels />)

    expect(await screen.findByText(t('models.catalog.noMetadata'))).toBeVisible()
  })

  it('given a metric with a known name when rendered then shows its translated label', async () => {
    answer('get', { '/admin/ml/models': listed([model({ metrics: [{ name: 'auc', value: 0.95 }] })]) })

    renderPage(<OtherModels />)

    expect(await screen.findByText(t('models.catalog.metric.auc'))).toBeVisible()
  })

  it('given a metric with an unknown name when rendered then shows the metric name as it is', async () => {
    answer('get', { '/admin/ml/models': listed([model({ metrics: [{ name: 'customMetric', value: 1.5 }] })]) })

    renderPage(<OtherModels />)

    expect(await screen.findByText('customMetric')).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error alert', async () => {
    answer('get', { '/admin/ml/models': new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<OtherModels />)

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given a mape metric when rendered then shows a percent-formatted value', async () => {
    answer('get', { '/admin/ml/models': listed([model({ metrics: [{ name: 'mape', value: 12.3 }] })]) })

    renderPage(<OtherModels />)

    expect(await screen.findByText(/%/)).toBeVisible()
  })

  it('given the api aborts when the page unmounts then does not set an error', async () => {
    answer('get', { '/admin/ml/models': new DOMException('aborted', 'AbortError') })

    renderPage(<OtherModels />)

    // A moment for the catch to run; no error alert.
    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
