import { formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { formatMs } from './metricsFormat'
import type { MetricsResponse } from './metricsResponse'
import { TableCard } from './TableCard'

type Props = {
  predictions: MetricsResponse['mlPredictions']
}

// Average latency of each ML model, next to its prediction count. The listing is empty on a
// fresh container that has not served a prediction yet, so the parent only renders this when
// predictions.length > 0.
export function MetricsMlPredictions({ predictions }: Props) {
  const t = useT()
  return (
    <TableCard title={t('metrics.ml')}>
      <thead>
        <tr>
          <th scope="col">{t('metrics.model')}</th>
          <th scope="col" className="admin-ml__num">
            {t('metrics.predictions')}
          </th>
          <th scope="col" className="admin-ml__num">
            {t('metrics.average')}
          </th>
        </tr>
      </thead>
      <tbody>
        {predictions.map((row) => (
          <tr key={row.model}>
            <td>{row.model}</td>
            <td className="admin-ml__num">{formatNumber(row.count)}</td>
            <td className="admin-ml__num">{formatMs(row.averageMs)}</td>
          </tr>
        ))}
      </tbody>
    </TableCard>
  )
}
