import { formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { ErrorRate, RouteText, StatusCodes, type SortKey } from './MetricsCommon'
import { formatMs } from './metricsFormat'
import type { EndpointMetric } from './metricsResponse'

type Props = {
  rows: EndpointMetric[]
  sortKey: SortKey
  onSort: (key: SortKey) => void
}

// Phone view: one compact card per endpoint (route on top, numbers in a small grid) and a
// sort-by dropdown that stands in for the table's sortable headers.
export function MetricsEndpointsCards({ rows, sortKey, onSort }: Props) {
  const t = useT()
  return (
    <div className="admin-ml__endpoints-cards">
      <label className="admin-ml__sort-select">
        {t('metrics.sortBy')}
        <select value={sortKey} onChange={(e) => onSort(e.target.value as SortKey)}>
          <option value="requests">{t('metrics.requests')}</option>
          <option value="errors">{t('metrics.errors')}</option>
          <option value="p95Ms">{t('metrics.p95')}</option>
        </select>
      </label>
      <ul className="admin-ml__endpoint-list">
        {rows.map((row) => (
          <li key={row.route} className="admin-ml__endpoint">
            <p className="admin-ml__endpoint-route">
              <RouteText route={row.route} />
            </p>
            <dl className="admin-ml__endpoint-stats">
              <div>
                <dt>{t('metrics.requests')}</dt>
                <dd>{formatNumber(row.requests)}</dd>
              </div>
              <div>
                <dt>{t('metrics.errors')}</dt>
                <dd>{formatNumber(row.errors)}</dd>
              </div>
              <div>
                <dt>{t('metrics.errorRate')}</dt>
                <dd>
                  <ErrorRate row={row} />
                </dd>
              </div>
              <div>
                <dt>{t('metrics.average')}</dt>
                <dd>{formatMs(row.averageMs)}</dd>
              </div>
              <div>
                <dt>{t('metrics.p95')}</dt>
                <dd>{formatMs(row.p95Ms)}</dd>
              </div>
              <div className="admin-ml__endpoint-codes">
                <dt>{t('metrics.statusCodes')}</dt>
                <dd>
                  <StatusCodes codes={row.statusCodes} />
                </dd>
              </div>
            </dl>
          </li>
        ))}
      </ul>
    </div>
  )
}
