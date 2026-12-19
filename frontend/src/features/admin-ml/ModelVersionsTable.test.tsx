import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ModelVersionsTable } from './ModelVersionsTable'
import type { GetModelVersionsResponse, ModelVersionItem } from './modelTypes'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const PATH = '/admin/ml/models/Category/versions'

function version(overrides: Partial<ModelVersionItem> = {}): ModelVersionItem {
  return {
    id: 'v-1',
    version: 2,
    status: 'Accepted',
    isActive: true,
    available: true,
    runId: 'r-1',
    createdAt: '2026-01-01T10:00:00Z',
    createdBy: 'u-1',
    algorithm: 'SdcaLog',
    settings: {},
    metrics: null,
    gateReasons: [],
    ...overrides,
  } as ModelVersionItem
}

function listed(versions: ModelVersionItem[]): GetModelVersionsResponse {
  return {
    model: 'Category',
    activeVersionId: versions.find((v) => v.isActive)?.id ?? null,
    loadedVersionId: versions.find((v) => v.isActive)?.id ?? null,
    versions,
  }
}

describe('ModelVersionsTable', () => {
  let confirmSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true)
  })

  afterEach(() => {
    confirmSpy.mockRestore()
  })

  it('when the component loads then shows a row per version', async () => {
    answer('get', { [PATH]: listed([version(), version({ id: 'v-2', version: 1, isActive: false, status: 'Rejected' })]) })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    expect(await screen.findByText(t('models.versionStatus.Accepted'))).toBeVisible()
    expect(screen.getByText(t('models.versionStatus.Rejected'))).toBeVisible()
  })

  it('given a non-active accepted version when the admin activates it then calls the api', async () => {
    answer('get', { [PATH]: listed([version({ id: 'v-2', version: 1, isActive: false })]) })
    answer('post', { '/admin/ml/models/Category/versions/v-2/activate': undefined })

    const { user } = renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    await user.click(await screen.findByRole('button', { name: t('models.activate') }))

    expect(api.post).toHaveBeenCalledWith('/admin/ml/models/Category/versions/v-2/activate')
  })

  it('given the admin says no when activating then does not call the api', async () => {
    confirmSpy.mockReturnValue(false)
    answer('get', { [PATH]: listed([version({ id: 'v-2', version: 1, isActive: false })]) })

    const { user } = renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    await user.click(await screen.findByRole('button', { name: t('models.activate') }))

    expect(api.post).not.toHaveBeenCalled()
  })

  it('given the api fails when the component loads then shows the error', async () => {
    answer('get', { [PATH]: new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given activating fails when the admin activates then shows the error', async () => {
    answer('get', { [PATH]: listed([version({ id: 'v-2', version: 1, isActive: false })]) })
    answer('post', { '/admin/ml/models/Category/versions/v-2/activate': new ApiError(409, 'ModelVersion.AlreadyActive', '') })

    const { user } = renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    await user.click(await screen.findByRole('button', { name: t('models.activate') }))

    expect(await screen.findByText(t('models.error.AlreadyActive'))).toBeVisible()
  })
})
