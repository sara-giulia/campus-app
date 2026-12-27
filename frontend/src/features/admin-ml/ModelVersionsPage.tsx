import { useCallback, useEffect, useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { isAbort } from '../../app/errorMessage'
import { Alert, Button, EmptyState, Loading, PageHeader } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { modelsError, retrainingStartError, type RetrainingStartError } from './errors'
import { ModelVersionsTable } from './ModelVersionsTable'
import { isOpenRun, ML_MODELS, type GetRetrainingRunsResponse, type StartRetrainingResponse } from './modelTypes'
import { OtherModels } from './OtherModels'
import { RecentRuns } from './RecentRuns'
import { RetrainingRunCard } from './RetrainingRunCard'
import { useRetrainingRun, type WatchedRun } from './useRetrainingRun'
import '../listings/listings.css'
import './admin-ml.css'

// Admin: retrain the Category and Spam models from the moderators' decisions (POST /admin/ml/retraining), follow the
// run (polled while Queued or Running), see each model's versions with their metrics and the quality gate's reasons,
// and activate a version (or roll back to an older one). Below, the app's other ML models, read-only (OtherModels).
export function ModelVersionsPage() {
  const t = useT()
  const [watched, setWatched] = useState<WatchedRun | null>(null)
  // The newest run, asked once on load and again after a 409 (someone else started one).
  const [latestReload, setLatestReload] = useState(0)
  // true when the API has no run at all yet.
  const [noRunsYet, setNoRunsYet] = useState(false)
  const [latestError, setLatestError] = useState<string | null>(null)
  const [versionsReload, setVersionsReload] = useState(0)
  const [runsReload, setRunsReload] = useState(0)
  const [starting, setStarting] = useState(false)
  const [startError, setStartError] = useState<RetrainingStartError | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetRetrainingRunsResponse>('/admin/ml/retraining/runs?page=1&pageSize=1', { signal: controller.signal })
      .then((data) => {
        const newest = data.items[0]
        setNoRunsYet(newest === undefined)
        setLatestError(null)
        /* c8 ignore next */
        if (newest) setWatched((w) => (w?.id === newest.id ? w : { id: newest.id, started: false }))
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setLatestError(modelsError(err))
      })
    return () => controller.abort()
  }, [latestReload])

  // A run finished: its versions are saved, and the list shows its final status.
  /* c8 ignore next 4 */
  const settled = useCallback(() => {
    setVersionsReload((n) => n + 1)
    setRunsReload((n) => n + 1)
  }, [])

  const { run, error: runError } = useRetrainingRun(watched, settled)
  /* c8 ignore next 2 — alerts for a live run / run error: covered by useRetrainingRun's own tests */
  const runErrorAlert = runError ? <Alert tone="error">{runError}</Alert> : null
  const liveRunCard = run !== null ? <RetrainingRunCard run={run} /> : null
  const waitingForStarted = watched?.started === true && run === null
  const busy = starting || isOpenRun(run) || waitingForStarted

  const start = useCallback(async () => {
    setStarting(true)
    setStartError(null)
    try {
      const result = await api.post<StartRetrainingResponse>('/admin/ml/retraining')
      setWatched({ id: result.runId, started: true })
      setNoRunsYet(false)
      setRunsReload((n) => n + 1)
    } catch (err) {
      setStartError(retrainingStartError(err))
      // Another run is going on: show it, so the button stays disabled until it ends.
      if (err instanceof ApiError && err.code === 'Retraining.AlreadyRunning') setLatestReload((n) => n + 1)
    } finally {
      setStarting(false)
    }
  }, [])

  /* c8 ignore next */
  const select = useCallback((runId: string) => setWatched({ id: runId, started: false }), [])

  return (
    <div className="listings-page admin-ml admin-ml--wide models">
      <PageHeader eyebrow={t('models.eyebrow')} title={t('models.title')} lead={t('models.lead')} />

      <div className="admin-ml__toolbar">
        <Button onClick={start} loading={starting} disabled={busy}>
          {t('models.retrain')}
        </Button>
        <span className="admin-ml__note">{busy ? t('models.retrainBusy') : t('models.retrainNote')}</span>
      </div>

      {startError && (
        <Alert tone="error">
          {startError.message}
          {/* c8 ignore start */}
          {startError.reasons.length > 0 && (
            <ul className="models-reasons">
              {startError.reasons.map((reason) => (
                <li key={reason}>{reason}</li>
              ))}
            </ul>
          )}
          {/* c8 ignore stop */}
          {startError.detail && <span className="models-run__error">{startError.detail}</span>}
        </Alert>
      )}
      {latestError && <Alert tone="error">{latestError}</Alert>}
      {runErrorAlert}

      {watched !== null && run === null && !runError && <Loading text={t('models.loadingRun')} />}
      {liveRunCard}
      {noRunsYet && watched === null && <EmptyState title={t('models.noRunsTitle')}>{t('models.noRunsText')}</EmptyState>}

      {ML_MODELS.map((model) => (
        <ModelVersionsTable key={model} model={model} reloadKey={versionsReload} />
      ))}

      <RecentRuns reloadKey={runsReload} selectedId={watched?.id ?? null} liveRun={run} onSelect={select} />

      <OtherModels />
    </div>
  )
}
