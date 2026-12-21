import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { RetrainingRunCard } from './RetrainingRunCard'
import type { RetrainingRunItem, RetrainingRunVersion } from './modelTypes'

function run(overrides: Partial<RetrainingRunItem> = {}): RetrainingRunItem {
  return {
    id: 'r-1',
    status: 'Queued',
    stage: null,
    progress: 0,
    requestedBy: 'u-1',
    requestedAt: '2026-01-01T10:00:00Z',
    startedAt: null,
    finishedAt: null,
    error: null,
    exampleCounts: {},
    models: [],
    versions: null,
    ...overrides,
  }
}

function version(overrides: Partial<RetrainingRunVersion> = {}): RetrainingRunVersion {
  return {
    id: 'v-1',
    model: 'Category',
    version: 2,
    status: 'Accepted',
    isActive: false,
    settings: {},
    gateReasons: [],
    ...overrides,
  }
}

describe('RetrainingRunCard', () => {
  it('given an open run when rendered then shows the current run title and the status badge', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Running', progress: 50, stage: 'TrainingCategory' })} />)

    expect(screen.getByRole('heading', { name: t('models.run.current') })).toBeVisible()
    expect(screen.getByText(t('models.runStatus.Running'))).toBeVisible()
    expect(screen.getByRole('progressbar', { name: t('models.run.progress') })).toHaveAttribute('aria-valuenow', '50')
    expect(screen.getByText(t('models.run.pollNote'))).toBeVisible()
  })

  it('given a finished run when rendered then shows the last run title and no poll note', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Succeeded', progress: 100, finishedAt: '2026-01-01T11:00:00Z' })} />)

    expect(screen.getByRole('heading', { name: t('models.run.last') })).toBeVisible()
    expect(screen.queryByText(t('models.run.pollNote'))).not.toBeInTheDocument()
  })

  it('given a running run with progress above 100 when rendered then clamps the progressbar', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Running', progress: 150 })} />)

    expect(screen.getByRole('progressbar')).toHaveAttribute('aria-valuenow', '100')
  })

  it('given a running run with negative progress when rendered then clamps the progressbar at 0', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Running', progress: -10 })} />)

    expect(screen.getByRole('progressbar')).toHaveAttribute('aria-valuenow', '0')
  })

  it('given no stage when running when rendered then shows the waiting label', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Running', stage: null })} />)

    expect(screen.getByText(t('models.run.waiting'))).toBeVisible()
  })

  it('given a failed run with an error when rendered then shows the failed message and the detail', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Failed', error: 'training crashed' })} />)

    expect(screen.getByText(t('models.run.failed'))).toBeVisible()
    expect(screen.getByText('training crashed')).toBeVisible()
  })

  it('given an interrupted run when rendered then shows the interrupted message', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Interrupted' })} />)

    expect(screen.getByText(t('models.run.interrupted'))).toBeVisible()
  })

  it('given a run with trained and skipped models when rendered then shows them', () => {
    renderPage(
      <RetrainingRunCard
        run={run({
          status: 'Succeeded',
          models: [
            { model: 'Category', trained: true, skipReason: null },
            { model: 'Spam', trained: false, skipReason: 'Spam: 2 spam examples, at least 5 needed.' },
          ],
        })}
      />,
    )

    expect(screen.getByText(t('models.run.trained'))).toBeVisible()
    expect(screen.getByText(t('models.run.skipped'))).toBeVisible()
  })

  it('given an open run with no models yet when rendered then shows the models pending note', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Running', stage: 'Loading', models: [] })} />)

    expect(screen.getByText(t('models.run.modelsPending'))).toBeVisible()
  })

  it('given a run with produced versions when rendered then shows them', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Succeeded', versions: [version({ isActive: true })] })} />)

    expect(screen.getByText(t('models.active'))).toBeVisible()
  })

  it('given accepted but inactive versions when rendered then shows the activate hint', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Succeeded', versions: [version({ isActive: false, status: 'Accepted' })] })} />)

    expect(screen.getByText(t('models.run.activateHint'))).toBeVisible()
  })

  it('given a rejected version with gate reasons when rendered then shows the reasons', () => {
    renderPage(
      <RetrainingRunCard
        run={run({
          status: 'Succeeded',
          versions: [version({ status: 'Rejected', gateReasons: ['macroF1 below threshold'] })],
        })}
      />,
    )

    expect(screen.getByText('macroF1 below threshold')).toBeVisible()
  })

  it('given a started run when rendered then shows the startedAt timestamp', () => {
    renderPage(<RetrainingRunCard run={run({ status: 'Running', startedAt: '2026-01-01T10:30:00Z' })} />)

    expect(screen.getByText(t('models.run.startedAt'))).toBeVisible()
  })
})
