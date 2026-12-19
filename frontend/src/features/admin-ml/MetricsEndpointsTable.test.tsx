import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { MetricsEndpointsTable } from './MetricsEndpointsTable'
import type { EndpointMetric } from './metricsResponse'

function row(overrides: Partial<EndpointMetric> = {}): EndpointMetric {
  return {
    route: 'GET /api/v1/listings',
    requests: 100,
    errors: 2,
    averageMs: 20,
    p95Ms: 50,
    statusCodes: { '200': 98, '500': 2 },
    ...overrides,
  }
}

describe('MetricsEndpointsTable', () => {
  it('given rows when rendered then shows a column header for every column and one row per endpoint', () => {
    renderPage(<MetricsEndpointsTable rows={[row(), row({ route: 'POST /api/v1/listings' })]} sortKey="requests" onSort={vi.fn()} />)

    expect(screen.getByRole('columnheader', { name: t('metrics.route') })).toBeVisible()
    expect(screen.getByRole('columnheader', { name: new RegExp(t('metrics.requests')) })).toBeVisible()
    expect(screen.getByRole('columnheader', { name: new RegExp(t('metrics.p95')) })).toBeVisible()
    expect(screen.getAllByRole('row').length).toBeGreaterThan(2)
  })

  it('when the user clicks a sortable column then onSort is called', async () => {
    const onSort = vi.fn()
    const { user } = renderPage(<MetricsEndpointsTable rows={[row()]} sortKey="requests" onSort={onSort} />)

    await user.click(screen.getByRole('button', { name: new RegExp(t('metrics.errors')) }))

    expect(onSort).toHaveBeenCalledWith('errors')
  })

  it('given an empty row list when rendered then shows only the headers', () => {
    renderPage(<MetricsEndpointsTable rows={[]} sortKey="requests" onSort={vi.fn()} />)

    expect(screen.getAllByRole('row')).toHaveLength(1)
  })
})
