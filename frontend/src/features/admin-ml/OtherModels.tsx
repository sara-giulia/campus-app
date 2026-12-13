import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { Alert, Badge, Card, Loading } from '../../app/ui'
import { formatDate, formatNumber, formatRon } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import type { TKey } from '../../i18n/ro'
import { modelsError } from './errors'
import type { GetMlModelsResponse, MlModelItem, MlModelKey } from './modelTypes'

const MODEL_NAMES: Record<MlModelKey, TKey> = {
  Category: 'models.model.Category',
  Spam: 'models.model.Spam',
  MessageSpam: 'models.catalog.name.MessageSpam',
  PriceRegression: 'models.catalog.name.PriceRegression',
  SimilarListings: 'models.catalog.name.SimilarListings',
  PhotoCategory: 'models.catalog.name.PhotoCategory',
  SemanticSearch: 'models.catalog.name.SemanticSearch',
}

// Only the models shown in this section (the non-retrainable ones) need a description.
const MODEL_DESCRIPTIONS: Partial<Record<MlModelKey, TKey>> = {
  MessageSpam: 'models.catalog.desc.MessageSpam',
  PriceRegression: 'models.catalog.desc.PriceRegression',
  SimilarListings: 'models.catalog.desc.SimilarListings',
  PhotoCategory: 'models.catalog.desc.PhotoCategory',
  SemanticSearch: 'models.catalog.desc.SemanticSearch',
}

// The metrics the API sends for these models; an unknown name is shown as it is.
const METRIC_LABELS: Record<string, TKey> = {
  f1AtThreshold: 'models.catalog.metric.f1AtThreshold',
  auc: 'models.catalog.metric.auc',
  precision: 'models.catalog.metric.precision',
  mae: 'models.catalog.metric.mae',
  mape: 'models.catalog.metric.mape',
  r2: 'models.catalog.metric.r2',
  precisionAt5: 'models.catalog.metric.precisionAt5',
  randomPrecisionAt5: 'models.catalog.metric.randomPrecisionAt5',
}

// MAE is in lei, MAPE in percent; the others are ratios between 0 and 1.
function formatMetric(name: string, value: number): string {
  if (name === 'mae') return formatRon(Math.round(value))
  if (name === 'mape') return `${formatNumber(value, { maximumFractionDigits: 1 })} %`
  return formatNumber(value, { minimumFractionDigits: 3, maximumFractionDigits: 3 })
}

// Admin: the ML models that are not retrained from this page (GET /admin/ml/models), read-only: what each one does,
// whether the API has it loaded, and its training date and key test metrics when its metadata file has them.
export function OtherModels() {
  const t = useT()
  const [items, setItems] = useState<MlModelItem[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetMlModelsResponse>('/admin/ml/models', { signal: controller.signal })
      .then((data) => {
        setItems(data.items.filter((item) => !item.retrainable))
        setError(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(modelsError(err))
      })
    return () => controller.abort()
  }, [])

  return (
    <Card className="listings-card models-catalog">
      <div>
        <h2 className="admin-ml__section-title models-catalog__title">{t('models.catalog.title')}</h2>
        <p className="admin-ml__note">{t('models.catalog.lead')}</p>
      </div>
      {error && <Alert tone="error">{error}</Alert>}
      {!error && items === null && <Loading text={t('models.catalog.loading')} />}
      {items !== null && (
        <ul className="models-catalog__list">
          {items.map((item) => (
            <ModelCard key={item.key} item={item} />
          ))}
        </ul>
      )}
    </Card>
  )
}

function ModelCard({ item }: Readonly<{ item: MlModelItem }>) {
  const t = useT()
  const description = MODEL_DESCRIPTIONS[item.key]
  const hasMetadata = item.trainedAt !== null || item.metrics.length > 0

  return (
    <li className="models-catalog__item">
      <div className="models-catalog__head">
        <h3 className="models-catalog__name">{t(MODEL_NAMES[item.key])}</h3>
        {item.loaded ? <Badge tone="success">{t('models.catalog.loaded')}</Badge> : <Badge tone="warning">{t('models.catalog.notLoaded')}</Badge>}
      </div>
      {description && <p className="models-catalog__desc">{t(description)}</p>}
      {hasMetadata ? (
        <dl className="models-catalog__facts">
          {item.trainedAt && (
            <div>
              <dt>{t('models.catalog.trainedAt')}</dt>
              <dd>
                <time dateTime={item.trainedAt}>{formatDate(item.trainedAt, { day: 'numeric', month: 'short', year: 'numeric' })}</time>
              </dd>
            </div>
          )}
          {item.metrics.map((metric) => (
            <div key={metric.name}>
              <dt>
                {(() => {
                  const label = METRIC_LABELS[metric.name]
                  return label ? t(label) : metric.name
                })()}
              </dt>
              <dd>{formatMetric(metric.name, metric.value)}</dd>
            </div>
          ))}
        </dl>
      ) : (
        <p className="models-catalog__muted">{t('models.catalog.noMetadata')}</p>
      )}
      <p className="models-catalog__note">{t('models.catalog.notRetrainable')}</p>
    </li>
  )
}
