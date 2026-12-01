import { Alert, Badge, Card } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { splitReasons, translateReason } from './errors'
import { formatTime } from './formatTime'
import {
  isOpenRun,
  MODEL_LABELS,
  RUN_STATUS_LABELS,
  RUN_STATUS_TONES,
  STAGE_LABELS,
  VERSION_STATUS_LABELS,
  VERSION_STATUS_TONES,
  type RetrainingRunItem,
} from './modelTypes'

interface RetrainingRunCardProps {
  readonly run: RetrainingRunItem
}

// The current (Queued or Running) or the last run: status, stage, progress, which models were trained or skipped,
// what the run produced (with the quality gate's reasons) and the error when it failed.
export function RetrainingRunCard({ run }: RetrainingRunCardProps) {
  const t = useT()
  const open = isOpenRun(run)
  const failed = run.status === 'Failed' || run.status === 'Interrupted'
  const progress = Math.max(0, Math.min(100, run.progress))

  return (
    <Card className="listings-card models-run">
      <div className="models-run__head" aria-live="polite">
        <h2 className="admin-ml__section-title">{open ? t('models.run.current') : t('models.run.last')}</h2>
        <Badge tone={RUN_STATUS_TONES[run.status]}>{t(RUN_STATUS_LABELS[run.status])}</Badge>
      </div>

      <dl className="models-run__facts">
        <div>
          <dt>{t('models.run.requestedAt')}</dt>
          <dd>{formatTime(run.requestedAt)}</dd>
        </div>
        {run.startedAt && (
          <div>
            <dt>{t('models.run.startedAt')}</dt>
            <dd>{formatTime(run.startedAt)}</dd>
          </div>
        )}
        {run.finishedAt && (
          <div>
            <dt>{t('models.run.finishedAt')}</dt>
            <dd>{formatTime(run.finishedAt)}</dd>
          </div>
        )}
        {open && (
          <div>
            <dt>{t('models.run.stage')}</dt>
            <dd>{run.stage ? t(STAGE_LABELS[run.stage]) : t('models.run.waiting')}</dd>
          </div>
        )}
      </dl>

      {(open || run.status === 'Succeeded') && (
        <div className="models-run__progress">
          <div
            className="models-progress"
            role="progressbar"
            aria-label={t('models.run.progress')}
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={progress}
          >
            <div className="models-progress__bar" style={{ width: `${progress}%` }} />
          </div>
          <span className="models-run__percent">{progress}%</span>
        </div>
      )}
      {open && <p className="admin-ml__note">{t('models.run.pollNote')}</p>}

      {run.models.length > 0 && (
        <div className="models-run__section">
          <h3 className="models-run__subtitle">{t('models.run.models')}</h3>
          <ul className="models-run__list">
            {run.models.map((m) => (
              <li key={m.model}>
                <strong>{t(MODEL_LABELS[m.model])}</strong>{' '}
                {m.trained ? (
                  <Badge tone="success">{t('models.run.trained')}</Badge>
                ) : (
                  <Badge tone="warning">{t('models.run.skipped')}</Badge>
                )}
                {!m.trained && m.skipReason && (
                  <ul className="models-reasons">
                    {splitReasons(m.skipReason).map((reason) => (
                      <li key={reason}>{translateReason(reason)}</li>
                    ))}
                  </ul>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}
      {open && run.models.length === 0 && <p className="admin-ml__note">{t('models.run.modelsPending')}</p>}

      {run.versions && run.versions.length > 0 && (
        <div className="models-run__section">
          <h3 className="models-run__subtitle">{t('models.run.produced')}</h3>
          <ul className="models-run__list">
            {run.versions.map((v) => (
              <li key={v.id}>
                <strong>
                  {t(MODEL_LABELS[v.model])} v{v.version}
                </strong>{' '}
                <Badge tone={VERSION_STATUS_TONES[v.status]}>{t(VERSION_STATUS_LABELS[v.status])}</Badge>
                {v.isActive && (
                  <>
                    {' '}
                    <Badge tone="accent">{t('models.active')}</Badge>
                  </>
                )}
                {v.gateReasons.length > 0 && (
                  <ul className="models-reasons">
                    {v.gateReasons.map((reason) => (
                      <li key={reason}>{reason}</li>
                    ))}
                  </ul>
                )}
              </li>
            ))}
          </ul>
          {run.versions.some((v) => v.status === 'Accepted' && !v.isActive) && (
            <p className="admin-ml__note">{t('models.run.activateHint')}</p>
          )}
        </div>
      )}

      {failed && (
        <Alert tone="error">
          {run.status === 'Interrupted' ? t('models.run.interrupted') : t('models.run.failed')}
          {run.error && <span className="models-run__error">{run.error}</span>}
        </Alert>
      )}
    </Card>
  )
}
