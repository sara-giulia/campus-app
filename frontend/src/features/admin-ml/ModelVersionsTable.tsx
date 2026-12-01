import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { Alert, Badge, Button, Loading } from '../../app/ui'
import { formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import type { TKey } from '../../i18n/ro'
import { activateVersionError, modelsError } from './errors'
import { formatTime } from './formatTime'
import {
  MODEL_LABELS,
  readMetrics,
  VERSION_STATUS_LABELS,
  VERSION_STATUS_TONES,
  type GetModelVersionsResponse,
  type MlModel,
  type ModelVersionItem,
  type VersionMetrics,
} from './modelTypes'
import { TableCard } from './TableCard'

interface ModelVersionsTableProps {
  readonly model: MlModel
  // Changes when a run finished, so the table asks for the versions again.
  readonly reloadKey: number
}

// The version history of one model (GET /admin/ml/models/{model}/versions), newest first, with "Activate" (a rollback
// is the same on an older version). After an activation the history is asked again.
export function ModelVersionsTable({ model, reloadKey }: ModelVersionsTableProps) {
  const t = useT()
  const [reloads, setReloads] = useState(0)
  const requestKey = `${reloadKey}#${reloads}`
  const [result, setResult] = useState<{ key: string; data: GetModelVersionsResponse } | null>(null)
  const [failure, setFailure] = useState<{ key: string; message: string } | null>(null)
  const [activating, setActivating] = useState<string | null>(null)
  const [activateError, setActivateError] = useState<string | null>(null)
  const [activated, setActivated] = useState<number | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetModelVersionsResponse>(`/admin/ml/models/${model}/versions`, { signal: controller.signal })
      .then((data) => {
        setResult({ key: requestKey, data })
        setFailure(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setFailure({ key: requestKey, message: modelsError(err) })
      })
    return () => controller.abort()
  }, [model, requestKey])

  const activate = useCallback(
    async (version: ModelVersionItem) => {
      if (!window.confirm(t('models.confirmActivate', { model: t(MODEL_LABELS[model]), version: version.version }))) return
      setActivating(version.id)
      setActivateError(null)
      setActivated(null)
      try {
        await api.post(`/admin/ml/models/${model}/versions/${version.id}/activate`)
        setActivated(version.version)
      } catch (err) {
        setActivateError(activateVersionError(err))
      } finally {
        setActivating(null)
        // Reload in every case: after a 409 or a 500 the active version may not be the one the table shows.
        setReloads((n) => n + 1)
      }
    },
    [model, t],
  )

  const data = result?.data ?? null
  const error = failure?.key === requestKey ? failure.message : null
  const title = t('models.versionsOf', { model: t(MODEL_LABELS[model]) })

  return (
    <div className="models-versions">
      {activateError && <Alert tone="error">{activateError}</Alert>}
      {activated !== null && (
        <Alert tone="success">{t('models.activated', { model: t(MODEL_LABELS[model]), version: activated })}</Alert>
      )}
      {error && <Alert tone="error">{error}</Alert>}
      {!error && data === null && <Loading text={t('models.loadingVersions')} />}
      {data !== null && (
        <TableCard title={title}>
          <thead>
            <tr>
              <th scope="col">{t('models.col.version')}</th>
              <th scope="col">{t('models.col.status')}</th>
              <th scope="col">{t('models.col.createdAt')}</th>
              <th scope="col">{t('models.col.createdBy')}</th>
              <th scope="col">{t('models.col.metrics')}</th>
              <th scope="col">{t('models.col.reasons')}</th>
              <th scope="col">{t('models.col.action')}</th>
            </tr>
          </thead>
          <tbody>
            {data.versions.length === 0 && (
              <tr>
                <td colSpan={7} className="admin-ml__note">
                  {t('models.noVersions')}
                </td>
              </tr>
            )}
            {data.versions.map((v) => (
              <tr key={v.id} className={v.isActive ? 'models-versions__active' : undefined}>
                <td>
                  <strong>v{v.version}</strong>
                  <span className="models-versions__algo">{v.algorithm}</span>
                </td>
                <td>
                  <span className="models-versions__badges">
                    <Badge tone={VERSION_STATUS_TONES[v.status]}>{t(VERSION_STATUS_LABELS[v.status])}</Badge>
                    {v.isActive && <Badge tone="accent">{t('models.active')}</Badge>}
                  </span>
                </td>
                <td>
                  <time dateTime={v.createdAt}>{formatTime(v.createdAt)}</time>
                </td>
                <td>
                  <Creator memberId={v.createdBy} />
                </td>
                <td>
                  <KeyMetrics model={model} version={v} />
                </td>
                <td className="models-versions__reasons">
                  {v.gateReasons.length > 0 ? (
                    <ul className="models-reasons">
                      {v.gateReasons.map((reason) => (
                        <li key={reason}>{reason}</li>
                      ))}
                    </ul>
                  ) : (
                    '–'
                  )}
                </td>
                <td>
                  <ActivateCell version={v} busy={activating === v.id} disabled={activating !== null} onActivate={activate} />
                </td>
              </tr>
            ))}
          </tbody>
        </TableCard>
      )}
    </div>
  )
}

interface ActivateCellProps {
  readonly version: ModelVersionItem
  readonly busy: boolean
  readonly disabled: boolean
  readonly onActivate: (version: ModelVersionItem) => void
}

// Hidden for the active version; disabled with the reason for a Rejected one or a BuiltIn file no longer shipped.
function ActivateCell({ version, busy, disabled, onActivate }: ActivateCellProps) {
  const t = useT()
  if (version.isActive) return <span className="admin-ml__note">{t('models.inUse')}</span>

  let blocked: string | null = null
  if (version.status === 'Rejected') blocked = t('models.cannotActivateRejected')
  else if (!version.available) blocked = t('models.cannotActivateUnavailable')

  return (
    <span className="models-versions__action">
      <Button
        variant="secondary"
        size="sm"
        loading={busy}
        disabled={disabled || blocked !== null}
        onClick={() => onActivate(version)}
        aria-describedby={blocked ? `why-${version.id}` : undefined}
      >
        {t('models.activate')}
      </Button>
      {blocked && (
        <span id={`why-${version.id}`} className="models-versions__why">
          {blocked}
        </span>
      )}
    </span>
  )
}

// The member who asked for the run (linked to their page), or "System" for a BuiltIn version.
function Creator({ memberId }: { readonly memberId: string | null }) {
  const t = useT()
  if (memberId === null) return <span className="admin-ml__note">{t('models.system')}</span>
  return (
    <Link to={`/members/${memberId}`} title={memberId} className="models-versions__member">
      {t('models.admin')} {memberId.slice(0, 8)}…
    </Link>
  )
}

interface MetricRow {
  label: TKey
  candidate: number | null | undefined
  current: number | null | undefined
  // true: a higher value is better (accuracy, F1, AUC); false: lower is better (errors counted).
  higherIsBetter: boolean
  integer?: boolean
}

function metricRows(model: MlModel, m: VersionMetrics): MetricRow[] {
  const cur = m.current.evaluation
  const cand = m.candidate
  if (model === 'Category') {
    return [
      { label: 'models.metric.vMicroAccuracy', candidate: cand.validation.microAccuracy, current: cur.validation.microAccuracy, higherIsBetter: true },
      { label: 'models.metric.vMacroF1', candidate: cand.validation.macroF1, current: cur.validation.macroF1, higherIsBetter: true },
      { label: 'models.metric.eMicroAccuracy', candidate: cand.external.microAccuracy, current: cur.external.microAccuracy, higherIsBetter: true },
    ]
  }
  return [
    { label: 'models.metric.vAuc', candidate: cand.validation.auc, current: cur.validation.auc, higherIsBetter: true },
    { label: 'models.metric.vF1', candidate: cand.validation.f1AtThreshold, current: cur.validation.f1AtThreshold, higherIsBetter: true },
    { label: 'models.metric.eFalsePositives', candidate: cand.external.falsePositives, current: cur.external.falsePositives, higherIsBetter: false, integer: true },
    { label: 'models.metric.eFalseNegatives', candidate: cand.external.falseNegatives, current: cur.external.falseNegatives, higherIsBetter: false, integer: true },
  ]
}

function formatMetric(value: number | null | undefined, integer: boolean): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '–'
  return integer ? formatNumber(value) : formatNumber(value, { minimumFractionDigits: 3, maximumFractionDigits: 3 })
}

function trendClass(row: MetricRow): string | undefined {
  if (row.candidate == null || row.current == null) return undefined
  const diff = row.candidate - row.current
  if (Math.abs(diff) < 1e-9) return undefined
  const better = row.higherIsBetter ? diff > 0 : diff < 0
  return better ? 'admin-ml__under' : 'admin-ml__over'
}

// The key validation (V) and external (E) metrics of the version next to those of the version that was active
// when it was trained, plus its threshold. BuiltIn versions have no metrics.
function KeyMetrics({ model, version }: { readonly model: MlModel; readonly version: ModelVersionItem }) {
  const t = useT()
  const metrics = readMetrics(version.metrics)
  if (metrics === null) return <span className="admin-ml__note">–</span>

  const threshold = model === 'Spam' ? version.settings.threshold : version.settings.minConfidence
  return (
    <div className="models-metrics">
      <span className="models-metrics__against">{t('models.metric.against', { version: metrics.current.version })}</span>
      <dl>
        {metricRows(model, metrics).map((row) => (
          <div key={row.label} className="models-metrics__row">
            <dt>{t(row.label)}</dt>
            <dd>
              <strong className={trendClass(row)}>{formatMetric(row.candidate, row.integer ?? false)}</strong>
              <span className="models-metrics__current">
                {' '}
                ({formatMetric(row.current, row.integer ?? false)})
              </span>
            </dd>
          </div>
        ))}
        {threshold != null && (
          <div className="models-metrics__row">
            <dt>{model === 'Spam' ? t('models.metric.threshold') : t('models.metric.minConfidence')}</dt>
            <dd>{formatNumber(threshold, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</dd>
          </div>
        )}
      </dl>
    </div>
  )
}
