import { Badge } from '../../app/ui'
import { formatNumber } from '../../i18n/format'
import type { EndpointMetric } from './metricsResponse'
import { HIGH_ERROR_RATE, errorRate, formatRate } from './metricsFormat'

export type SortKey = 'requests' | 'errors' | 'p95Ms'

export function SortHeader({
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

// The error rate, as a red badge when it is high.
export function ErrorRate({ row }: { row: EndpointMetric }) {
  const rate = errorRate(row)
  return rate >= HIGH_ERROR_RATE ? <Badge tone="danger">{formatRate(rate)}</Badge> : <>{formatRate(rate)}</>
}

// "GET /api/v1/listings/{id}/photos" may break only right after a "/" (a <wbr> there), never inside a word.
// The key pairs the index with the segment text so repeated segments still get a stable, unique key.
export function RouteText({ route }: { route: string }) {
  const parts = route.split('/')
  return (
    <>
      {parts.map((part, i) => (
        <span key={`${i}:${part}`}>
          {part}
          {i < parts.length - 1 && (
            <>
              /<wbr />
            </>
          )}
        </span>
      ))}
    </>
  )
}

// "200×120 · 404×3 · 500×1", error classes (4xx/5xx) highlighted; 499 (client closed the request) is not an error.
export function StatusCodes({ codes }: { codes: Record<string, number> }) {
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
