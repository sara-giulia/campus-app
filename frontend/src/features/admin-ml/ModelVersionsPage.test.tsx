import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { ModelVersionsPage } from './ModelVersionsPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const LATEST = '/admin/ml/retraining/runs?page=1&pageSize=1'
const CATEGORY_VERSIONS = '/admin/ml/models/Category/versions'
const SPAM_VERSIONS = '/admin/ml/models/Spam/versions'
const RUNS = '/admin/ml/retraining/runs?page=1&pageSize=5'
const MODELS = '/admin/ml/models'

const emptyVersions = { model: 'Category', activeVersionId: null, loadedVersionId: null, versions: [] }

describe('ModelVersionsPage', () => {
  it('when the page opens then shows the title and the retrain button', async () => {
    answer('get', {
      [LATEST]: { items: [], totalCount: 0, page: 1, pageSize: 1, totalPages: 1 },
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
    })

    renderPage(<ModelVersionsPage />, { member: ADMIN })

    expect(await screen.findByRole('heading', { name: t('models.title') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('models.retrain') })).toBeVisible()
  })

  it('given no runs when the page opens then shows the no runs state', async () => {
    answer('get', {
      [LATEST]: { items: [], totalCount: 0, page: 1, pageSize: 1, totalPages: 1 },
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
    })

    renderPage(<ModelVersionsPage />, { member: ADMIN })

    expect(await screen.findByText(t('models.noRunsTitle'))).toBeVisible()
  })

  it('when the admin starts a retrain then calls the api and reloads', async () => {
    answer('get', {
      [LATEST]: { items: [], totalCount: 0, page: 1, pageSize: 1, totalPages: 1 },
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
    })
    answer('post', { '/admin/ml/retraining': { runId: 'r-new' } })
    const { user } = renderPage(<ModelVersionsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('models.retrain') }))

    expect(api.post).toHaveBeenCalledWith('/admin/ml/retraining')
  })

  it('given retrain already running when started then shows the already running alert', async () => {
    answer('get', {
      [LATEST]: { items: [], totalCount: 0, page: 1, pageSize: 1, totalPages: 1 },
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
    })
    answer('post', { '/admin/ml/retraining': new ApiError(409, 'Retraining.AlreadyRunning', '') })

    const { user } = renderPage(<ModelVersionsPage />, { member: ADMIN })
    await user.click(await screen.findByRole('button', { name: t('models.retrain') }))

    expect(await screen.findByText(t('models.error.AlreadyRunning'))).toBeVisible()
  })

  it('given the latest run api fails when the page opens then shows the error', async () => {
    answer('get', {
      [LATEST]: new ApiError(403, 'Http.403', ''),
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
    })

    renderPage(<ModelVersionsPage />, { member: ADMIN })

    expect(await screen.findByText(t('models.error.Http.403'))).toBeVisible()
  })

  it('given retraining is disabled when started then shows the Disabled alert with the server detail', async () => {
    answer('get', {
      [LATEST]: { items: [], totalCount: 0, page: 1, pageSize: 1, totalPages: 1 },
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
    })
    answer('post', { '/admin/ml/retraining': new ApiError(503, 'Retraining.Disabled', 'config missing') })

    const { user } = renderPage(<ModelVersionsPage />, { member: ADMIN })
    await user.click(await screen.findByRole('button', { name: t('models.retrain') }))

    expect(await screen.findByText('config missing')).toBeVisible()
  })

  it('given retrain succeeds when started then shows the loading-run placeholder while the run fetches', async () => {
    answer('get', {
      [LATEST]: { items: [], totalCount: 0, page: 1, pageSize: 1, totalPages: 1 },
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
      '/admin/ml/retraining/runs/r-new': new Promise(() => {}),
    })
    answer('post', { '/admin/ml/retraining': { runId: 'r-new' } })

    const { user } = renderPage(<ModelVersionsPage />, { member: ADMIN })

    await user.click(await screen.findByRole('button', { name: t('models.retrain') }))

    // Starting a retrain sets watched while the run fetch is pending; the UI shows loadingRun.
    expect(await screen.findByText(t('models.loadingRun'))).toBeVisible()
  })

  it('given the latest-run api aborts when unmounted then stays silent', async () => {
    answer('get', {
      [LATEST]: new DOMException('aborted', 'AbortError'),
      [CATEGORY_VERSIONS]: { ...emptyVersions, model: 'Category' },
      [SPAM_VERSIONS]: { ...emptyVersions, model: 'Spam' },
      [RUNS]: { items: [], totalCount: 0, page: 1, pageSize: 5, totalPages: 1 },
      [MODELS]: { items: [] },
    })

    renderPage(<ModelVersionsPage />, { member: ADMIN })

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
