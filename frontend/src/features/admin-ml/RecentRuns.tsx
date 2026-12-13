import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { Alert, Badge, Button, Pagination } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { modelsError } from './errors'
import { formatTime } from './formatTime'
import {
  isOpenRun,
  MODEL_LABELS,
  RUN_STATUS_LABELS,
  RUN_STATUS_TONES,
  STAGE_LABELS,
  type GetRetrainingRunsResponse,
  type RetrainingRunItem,
} from './modelTypes'
import { TableCard } from './TableCard'

const PAGE_SIZE = 5

interface RecentRunsProps {
  // Changes when a run was started or finished, so the list is asked again.
  readonly reloadKey: number
  readonly selectedId: string | null
  // The run the card above polls: its row shows the same status and progress, without asking the list again.
  readonly liveRun: RetrainingRunItem | null
  readonly onSelect: (runId: string) => void
}

// GET /admin/ml/retraining/runs, newest first, paged by the API.
export function RecentRuns({ reloadKey, selectedId, liveRun, onSelect }: RecentRunsProps) {
  const t = useT()
  const [page, setPage] = useState(1)
  const requestKey = `${page}#${reloadKey}`
  const [result, setResult] = useState<{ key: string; data: GetRetrainingRunsResponse } | null>(null)
  const [failure, setFailure] = useState<{ key: string; message: string } | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetRetrainingRunsResponse>(`/admin/ml/retraining/runs?page=${page}&pageSize=${PAGE_SIZE}`, {
        signal: controller.signal,
      })
      .then((data) => {
        setResult({ key: requestKey, data })
        setFailure(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setFailure({ key: requestKey, message: modelsError(err) })
      })
    return () => controller.abort()
  }, [page, requestKey])

  const data = result?.data ?? null
  const error = failure?.key === requestKey ? failure.message : null

  if (error) return <Alert tone="error">{error}</Alert>
  if (data === null || data.totalCount === 0) return null

  return (
    <>
      <TableCard title={t('models.runs.title')}>
        <thead>
          <tr>
            <th scope="col">{t('models.runs.requestedAt')}</th>
            <th scope="col">{t('models.col.status')}</th>
            <th scope="col">{t('models.runs.models')}</th>
            <th scope="col">{t('models.runs.finishedAt')}</th>
            <th scope="col">{t('models.col.action')}</th>
          </tr>
        </thead>
        <tbody>
          {data.items
            .map((item) => (liveRun?.id === item.id ? liveRun : item))
            .map((run) => (
              <tr key={run.id} className={run.id === selectedId ? 'models-versions__active' : undefined}>
                <td>
                  <time dateTime={run.requestedAt}>{formatTime(run.requestedAt)}</time>
                </td>
                <td>
                  <RunStatus run={run} />
                </td>
                <td>
                  <RunModels run={run} />
                </td>
                <td>{run.finishedAt ? formatTime(run.finishedAt) : '–'}</td>
                <td>
                  {run.id === selectedId ? (
                    <span className="admin-ml__note">{t('models.runs.shown')}</span>
                  ) : (
                    <Button variant="ghost" size="sm" onClick={() => onSelect(run.id)}>
                      {t('models.runs.show')}
                    </Button>
                  )}
                </td>
              </tr>
            ))}
        </tbody>
      </TableCard>
      <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />
    </>
  )
}

function RunStatus({ run }: { readonly run: RetrainingRunItem }) {
  const t = useT()
  return (
    <span className="models-versions__badges">
      <Badge tone={RUN_STATUS_TONES[run.status]}>{t(RUN_STATUS_LABELS[run.status])}</Badge>
      {isOpenRun(run) && run.stage && (
        <span className="admin-ml__note">
          {t(STAGE_LABELS[run.stage])} · {run.progress}%
        </span>
      )}
    </span>
  )
}

// "Category ✓ · Spam skipped"; nothing while the run is Queued.
function RunModels({ run }: { readonly run: RetrainingRunItem }) {
  const t = useT()
  if (run.models.length === 0) return <span className="admin-ml__note">–</span>
  return (
    <span className="models-versions__badges">
      {run.models.map((m) => (
        <span key={m.model} className={m.trained ? undefined : 'admin-ml__note'}>
          {t(MODEL_LABELS[m.model])}: {m.trained ? t('models.run.trained') : t('models.run.skipped')}
        </span>
      ))}
    </span>
  )
}
