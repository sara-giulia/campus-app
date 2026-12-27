import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { MetricsPage } from './MetricsPage'
import type { MetricsResponse } from './metricsResponse'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function metrics(overrides: Partial<MetricsResponse> = {}): MetricsResponse {
  return {
    endpoints: [{ route: 'GET /api/v1/listings', requests: 100, errors: 1, averageMs: 20, p95Ms: 40, statusCodes: { '200': 99, '500': 1 } }],
    mlPredictions: [{ model: 'Category', count: 50, averageMs: 5 }],
    ...overrides,
  }
}

describe('MetricsPage', () => {
  it('when the page opens then shows the title, refresh button and the options toggle', async () => {
    answer('get', { '/admin/metrics': metrics() })

    renderPage(<MetricsPage />)

    expect(await screen.findByRole('heading', { name: t('metrics.title') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('metrics.refresh') })).toBeVisible()
    expect(screen.getByRole('checkbox', { name: new RegExp(t('metrics.showOptions')) })).toBeVisible()
  })

  it('given metrics when the page opens then shows the endpoints section', async () => {
    answer('get', { '/admin/metrics': metrics() })

    renderPage(<MetricsPage />)

    expect(await screen.findByRole('heading', { name: t('metrics.endpoints') })).toBeVisible()
  })

  it('given no data when the page opens then shows the empty state', async () => {
    answer('get', { '/admin/metrics': { endpoints: [], mlPredictions: [] } })

    renderPage(<MetricsPage />)

    expect(await screen.findByText(t('metrics.emptyTitle'))).toBeVisible()
  })

  it('given a body with wrong shape when the page opens then shows the unexpected error', async () => {
    answer('get', { '/admin/metrics': { bogus: 'yes' } })

    renderPage(<MetricsPage />)

    expect(await screen.findByText(t('metrics.error.unexpected'))).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { '/admin/metrics': new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<MetricsPage />)

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given the admin toggles the OPTIONS checkbox when clicked then its checked state flips', async () => {
    answer('get', { '/admin/metrics': metrics() })
    const { user } = renderPage(<MetricsPage />)

    const toggle = await screen.findByRole('checkbox', { name: new RegExp(t('metrics.showOptions')) })
    expect(toggle).not.toBeChecked()
    await user.click(toggle)
    expect(toggle).toBeChecked()
  })
})
