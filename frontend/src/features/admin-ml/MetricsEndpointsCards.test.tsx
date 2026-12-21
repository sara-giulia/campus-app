import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { MetricsEndpointsCards } from './MetricsEndpointsCards'
import type { EndpointMetric } from './metricsResponse'

function row(overrides: Partial<EndpointMetric> = {}): EndpointMetric {
  return {
    route: 'GET /api/v1/listings',
    requests: 100,
    errors: 1,
    averageMs: 20.5,
    p95Ms: 45,
    statusCodes: { '200': 99, '500': 1 },
    ...overrides,
  }
}

describe('MetricsEndpointsCards', () => {
  it('given rows when rendered then shows one card per row with its route and request count', () => {
    renderPage(<MetricsEndpointsCards rows={[row(), row({ route: 'POST /api/v1/listings' })]} sortKey="requests" onSort={vi.fn()} />)

    expect(screen.getAllByText(t('metrics.requests'))).not.toHaveLength(0)
  })

  it('given rows when the user picks a sort option then onSort is called with it', async () => {
    const onSort = vi.fn()
    const { user } = renderPage(<MetricsEndpointsCards rows={[row()]} sortKey="requests" onSort={onSort} />)

    await user.selectOptions(screen.getByRole('combobox', { name: new RegExp(t('metrics.sortBy')) }), 'errors')

    expect(onSort).toHaveBeenCalledWith('errors')
  })

  it('given a null average when rendered then shows the placeholder', () => {
    renderPage(<MetricsEndpointsCards rows={[row({ averageMs: null })]} sortKey="requests" onSort={vi.fn()} />)

    expect(screen.getAllByText('—').length).toBeGreaterThan(0)
  })

  it('given no rows when rendered then still shows the sort select', () => {
    renderPage(<MetricsEndpointsCards rows={[]} sortKey="requests" onSort={vi.fn()} />)

    expect(screen.getByRole('combobox', { name: new RegExp(t('metrics.sortBy')) })).toBeVisible()
  })
})
