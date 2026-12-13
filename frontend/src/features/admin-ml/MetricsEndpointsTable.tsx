import { formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { ErrorRate, RouteText, SortHeader, StatusCodes, type SortKey } from './MetricsCommon'
import { formatMs } from './metricsFormat'
import type { EndpointMetric } from './metricsResponse'

type Props = {
  rows: EndpointMetric[]
  sortKey: SortKey
  onSort: (key: SortKey) => void
}

// Desktop view: one wide table with sortable requests / errors / p95 columns and a fixed error
// rate column. Hidden below a breakpoint by the CSS, which reveals the cards view instead.
export function MetricsEndpointsTable({ rows, sortKey, onSort }: Props) {
  const t = useT()
  return (
    <div className="admin-ml__table-wrap admin-ml__endpoints-table">
      <table className="admin-ml__table">
        <thead>
          <tr>
            <th scope="col">{t('metrics.route')}</th>
            <SortHeader label={t('metrics.requests')} column="requests" active={sortKey} onSort={onSort} />
            <SortHeader label={t('metrics.errors')} column="errors" active={sortKey} onSort={onSort} />
            <th scope="col" className="admin-ml__num">
              {t('metrics.errorRate')}
            </th>
            <th scope="col" className="admin-ml__num">
              {t('metrics.average')}
            </th>
            <SortHeader label={t('metrics.p95')} column="p95Ms" active={sortKey} onSort={onSort} />
            <th scope="col">{t('metrics.statusCodes')}</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.route}>
              <td className="admin-ml__route">
                <RouteText route={row.route} />
              </td>
              <td className="admin-ml__num">{formatNumber(row.requests)}</td>
              <td className="admin-ml__num">{formatNumber(row.errors)}</td>
              <td className="admin-ml__num">
                <ErrorRate row={row} />
              </td>
              <td className="admin-ml__num">{formatMs(row.averageMs)}</td>
              <td className="admin-ml__num">{formatMs(row.p95Ms)}</td>
              <td>
                <StatusCodes codes={row.statusCodes} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
