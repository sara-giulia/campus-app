import { useCallback, useEffect, useMemo, useState } from 'react'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { Alert, Badge, Button, EmptyState, Loading, PageHeader } from '../../app/ui'
import { formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { metricsError } from './errors'
import { translate } from '../../i18n/store'
import '../listings/listings.css'
import './admin-ml.css'
import { TableCard } from './TableCard'

import { parseMetrics, type EndpointMetric, type MetricsResponse } from './metricsResponse'

type SortKey = 'requests' | 'errors' | 'p95Ms'

// Error rate (0..1) at or above which a row is shown as a problem.
const HIGH_ERROR_RATE = 0.05

// Route keys look like "OPTIONS /api/v1/listings".
function isOptionsRoute(route: string): boolean {
  return route.toUpperCase().startsWith('OPTIONS')
}

function errorRate(row: EndpointMetric): number {
  return row.requests === 0 ? 0 : row.errors / row.requests
}

// Admin: request counts, errors and latency per endpoint, plus the ML predictions.
export function MetricsPage() {
  const t = useT()
  const [data, setData] = useState<MetricsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [sortKey, setSortKey] = useState<SortKey>('requests')
  const [reloads, setReloads] = useState(0)
  const [showOptions, setShowOptions] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<unknown>('/admin/metrics', { signal: controller.signal })
      .then((body) => {
        // A body that is not a snapshot is an error message, never a crash.
        const result = parseMetrics(body)
        setData(result)
        setError(result === null ? translate('metrics.error.unexpected') : null)
        setLoading(false)
      })
      .catch((err: unknown) => {
        if (isAbort(err)) return
        setError(metricsError(err))
        setLoading(false)
      })
    return () => controller.abort()
  }, [reloads])

  const refresh = useCallback(() => {
    setLoading(true)
    setReloads((n) => n + 1)
  }, [])

  const sorted = useMemo(
    () =>
      data
        ? data.endpoints
            .filter((e) => showOptions || !isOptionsRoute(e.route))
            .sort((a, b) => (b[sortKey] ?? -1) - (a[sortKey] ?? -1))
        : [],
    [data, sortKey, showOptions],
  )

  return (
    <div className="listings-page admin-ml admin-ml--wide">
      <PageHeader eyebrow={t('metrics.eyebrow')} title={t('metrics.title')} lead={t('metrics.lead')} />
      <div className="admin-ml__toolbar">
        <Button variant="secondary" onClick={refresh} loading={loading && data !== null}>
          {t('metrics.refresh')}
        </Button>
        <label className="admin-ml__toggle">
          <input type="checkbox" checked={showOptions} onChange={(e) => setShowOptions(e.target.checked)} />
          {t('metrics.showOptions')}
        </label>
        <span className="admin-ml__note">{t('metrics.resetNote')}</span>
      </div>
      {error && <Alert tone="error">{error}</Alert>}
      {!error && loading && data === null && <Loading text={t('metrics.loading')} />}
      {data !== null && data.endpoints.length === 0 && data.mlPredictions.length === 0 && (
        <EmptyState title={t('metrics.emptyTitle')}>{t('metrics.emptyText')}</EmptyState>
      )}

      {data !== null && data.endpoints.length > 0 && (
        <TableCard title={t('metrics.endpoints')}>
          <thead>
            <tr>
              <th scope="col">{t('metrics.route')}</th>
              <SortHeader label={t('metrics.requests')} column="requests" active={sortKey} onSort={setSortKey} />
              <SortHeader label={t('metrics.errors')} column="errors" active={sortKey} onSort={setSortKey} />
              <th scope="col" className="admin-ml__num">{t('metrics.errorRate')}</th>
              <th scope="col" className="admin-ml__num">{t('metrics.average')}</th>
              <SortHeader label={t('metrics.p95')} column="p95Ms" active={sortKey} onSort={setSortKey} />
              <th scope="col">{t('metrics.statusCodes')}</th>
            </tr>
          </thead>
          <tbody>
            {sorted.map((row) => {
              const rate = errorRate(row)
              return (
                <tr key={row.route}>
                  <td className="admin-ml__route">{row.route}</td>
                  <td className="admin-ml__num">{formatNumber(row.requests)}</td>
                  <td className="admin-ml__num">{formatNumber(row.errors)}</td>
                  <td className="admin-ml__num">
                    {rate >= HIGH_ERROR_RATE ? (
                      <Badge tone="danger">{formatRate(rate)}</Badge>
                    ) : (
                      formatRate(rate)
                    )}
                  </td>
                  <td className="admin-ml__num">{formatMs(row.averageMs)}</td>
                  <td className="admin-ml__num">{formatMs(row.p95Ms)}</td>
                  <td>
                    <StatusCodes codes={row.statusCodes} />
                  </td>
                </tr>
              )
            })}
          </tbody>
        </TableCard>
      )}

      {data !== null && data.mlPredictions.length > 0 && (
        <TableCard title={t('metrics.ml')}>
          <thead>
            <tr>
              <th scope="col">{t('metrics.model')}</th>
              <th scope="col" className="admin-ml__num">{t('metrics.predictions')}</th>
              <th scope="col" className="admin-ml__num">{t('metrics.average')}</th>
            </tr>
          </thead>
          <tbody>
            {data.mlPredictions.map((row) => (
              <tr key={row.model}>
                <td>{row.model}</td>
                <td className="admin-ml__num">{formatNumber(row.count)}</td>
                <td className="admin-ml__num">{formatMs(row.averageMs)}</td>
              </tr>
            ))}
          </tbody>
        </TableCard>
      )}
    </div>
  )
}

function SortHeader({
  label,
  column,
  active,
  onSort,
}: {
  label: string
  column: SortKey
  active: SortKey
  onSort: (key: SortKey) => void
}) {
  const selected = active === column
  return (
    <th scope="col" className="admin-ml__num" aria-sort={selected ? 'descending' : 'none'}>
      <button
        type="button"
        className={selected ? 'admin-ml__sort admin-ml__sort--active' : 'admin-ml__sort'}
        onClick={() => onSort(column)}
      >
        {label}
        {selected ? ' ↓' : ''}
      </button>
    </th>
  )
}

// "200×120 · 404×3 · 500×1", error classes (4xx/5xx) highlighted; 499 (client closed the request) is not an error.
function StatusCodes({ codes }: { codes: Record<string, number> }) {
  const entries = Object.entries(codes).sort(([a], [b]) => a.localeCompare(b))
  return (
    <span className="admin-ml__codes">
      {entries.map(([code, count]) => (
        <span key={code} className={Number(code) >= 400 && Number(code) !== 499 ? 'admin-ml__over' : undefined}>
          {code}×{formatNumber(count)}
        </span>
      ))}
    </span>
  )
}

function formatMs(value: number | null): string {
  if (value === null) return '—'
  return `${formatNumber(value, { maximumFractionDigits: 1 })} ms`
}

function formatRate(rate: number): string {
  return `${formatNumber(rate * 100, { maximumFractionDigits: 1 })}%`
}
