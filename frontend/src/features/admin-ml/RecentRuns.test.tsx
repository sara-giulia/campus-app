import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { RecentRuns } from './RecentRuns'
import type { GetRetrainingRunsResponse, RetrainingRunItem } from './modelTypes'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const PATH = '/admin/ml/retraining/runs?page=1&pageSize=5'

function run(overrides: Partial<RetrainingRunItem> = {}): RetrainingRunItem {
  return {
    id: 'r-1',
    status: 'Succeeded',
    stage: null,
    progress: 100,
    requestedBy: 'u-1',
    requestedAt: '2026-01-01T10:00:00Z',
    startedAt: '2026-01-01T10:01:00Z',
    finishedAt: '2026-01-01T10:10:00Z',
    error: null,
    exampleCounts: {},
    models: [{ model: 'Category', trained: true, skipReason: null }],
    versions: null,
    ...overrides,
  }
}

function listed(items: RetrainingRunItem[]): GetRetrainingRunsResponse {
  return { items, totalCount: items.length, page: 1, pageSize: 5, totalPages: 1 }
}

describe('RecentRuns', () => {
  it('given no runs when the component loads then shows nothing', async () => {
    answer('get', { [PATH]: listed([]) })

    const { container } = renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={vi.fn()} />)

    await new Promise((r) => setTimeout(r, 0))
    expect(container.firstChild).toBeNull()
  })

  it('given runs when the component loads then shows the runs table with each run', async () => {
    answer('get', { [PATH]: listed([run()]) })

    renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={vi.fn()} />)

    expect(await screen.findByRole('heading', { name: t('models.runs.title') })).toBeVisible()
    expect(screen.getByText(t('models.runStatus.Succeeded'))).toBeVisible()
  })

  it('given a run with no finishedAt when the component loads then shows a dash', async () => {
    answer('get', { [PATH]: listed([run({ finishedAt: null })]) })

    renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={vi.fn()} />)

    await screen.findByRole('heading', { name: t('models.runs.title') })
    expect(screen.getByText('–', { selector: 'td' })).toBeVisible()
  })

  it('when the user selects a run then onSelect is called with its id', async () => {
    answer('get', { [PATH]: listed([run()]) })
    const onSelect = vi.fn()

    const { user } = renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={onSelect} />)

    await user.click(await screen.findByRole('button', { name: t('models.runs.show') }))
    expect(onSelect).toHaveBeenCalledWith('r-1')
  })

  it('given the run is already selected when shown then shows the shown note instead of the show button', async () => {
    answer('get', { [PATH]: listed([run()]) })

    renderPage(<RecentRuns reloadKey={0} selectedId="r-1" liveRun={null} onSelect={vi.fn()} />)

    expect(await screen.findByText(t('models.runs.shown'))).toBeVisible()
  })

  it('given an open live run when rendered then shows its stage and progress', async () => {
    answer('get', { [PATH]: listed([run({ status: 'Succeeded' })]) })
    const live: RetrainingRunItem = run({ status: 'Running', stage: 'TrainingCategory', progress: 42 })

    renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={live} onSelect={vi.fn()} />)

    expect(await screen.findByText(/42%/)).toBeVisible()
  })

  it('given a run with no models yet when rendered then shows the dash', async () => {
    answer('get', { [PATH]: listed([run({ models: [] })]) })

    renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={vi.fn()} />)

    expect(await screen.findAllByText('–')).not.toHaveLength(0)
  })

  it('given the api fails when the component loads then shows the error', async () => {
    answer('get', { [PATH]: new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={vi.fn()} />)

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given a skipped model when rendered then shows the skipped label', async () => {
    answer('get', {
      [PATH]: listed([run({ models: [{ model: 'Spam', trained: false, skipReason: 'Spam: 2 spam examples, at least 5 needed.' }] })]),
    })

    renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={vi.fn()} />)

    expect(await screen.findByText(new RegExp(t('models.run.skipped')))).toBeVisible()
  })

  it('given the api aborts when the component unmounts then does not set a failure', async () => {
    answer('get', { [PATH]: new DOMException('aborted', 'AbortError') })

    renderPage(<RecentRuns reloadKey={0} selectedId={null} liveRun={null} onSelect={vi.fn()} />)

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
