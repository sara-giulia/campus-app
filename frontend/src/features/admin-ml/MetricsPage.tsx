import { Alert, Button, Card, EmptyState, Loading, PageHeader } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import '../listings/listings.css'
import './admin-ml.css'
import { MetricsEndpointsCards } from './MetricsEndpointsCards'
import { MetricsEndpointsTable } from './MetricsEndpointsTable'
import { MetricsMlPredictions } from './MetricsMlPredictions'
import { useAdminMetrics } from './useAdminMetrics'

// Admin: request counts, errors and latency per endpoint, plus the ML predictions.
export function MetricsPage() {
  const t = useT()
  const { data, error, loading, sortKey, setSortKey, refresh, showOptions, setShowOptions, sorted } = useAdminMetrics()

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
          <MetricsEndpointsTable rows={sorted} sortKey={sortKey} onSort={setSortKey} />
          <MetricsEndpointsCards rows={sorted} sortKey={sortKey} onSort={setSortKey} />
        </Card>
      )}

      {data !== null && data.mlPredictions.length > 0 && <MetricsMlPredictions predictions={data.mlPredictions} />}
    </div>
  )
}
