import { useCallback, useEffect, useMemo, useState } from 'react'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { Alert, Badge, Button, Card, EmptyState, Loading, PageHeader } from '../../app/ui'
import { formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { metricsError } from './errors'
import '../listings/listings.css'
import './admin-ml.css'

// GET /api/v1/admin/metrics: an in-memory snapshot since the last server restart.
interface EndpointMetric {
  route: string
  requests: number
  errors: number
  averageMs: number
  p95Ms: number
  statusCodes: Record<string, number>
}

interface MlPredictionMetric {
  model: string
  count: number
  averageMs: number
}

interface MetricsResponse {
  endpoints: EndpointMetric[]
  mlPredictions: MlPredictionMetric[]
}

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
      .get<MetricsResponse>('/admin/metrics', { signal: controller.signal })
      .then((result) => {
        setData(result)
        setError(null)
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
        ? data.endpoints.filter((e) => showOptions || !isOptionsRoute(e.route)).sort((a, b) => b[sortKey] - a[sortKey])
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
        <Card className="listings-card">
          <h2 className="admin-ml__section-title">{t('metrics.endpoints')}</h2>
          <div className="admin-ml__table-wrap">
            <table className="admin-ml__table">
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
                      <td>{row.route}</td>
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
            </table>
          </div>
        </Card>
      )}

      {data !== null && data.mlPredictions.length > 0 && (
        <Card className="listings-card">
          <h2 className="admin-ml__section-title">{t('metrics.ml')}</h2>
          <div className="admin-ml__table-wrap">
            <table className="admin-ml__table">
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
            </table>
          </div>
        </Card>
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

function formatMs(value: number): string {
  return `${formatNumber(value, { maximumFractionDigits: 1 })} ms`
}

function formatRate(rate: number): string {
  return `${formatNumber(rate * 100, { maximumFractionDigits: 1 })}%`
}
