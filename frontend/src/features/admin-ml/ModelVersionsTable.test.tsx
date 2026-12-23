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

  it('given a version with gate reasons when rendered then lists each reason', async () => {
    answer('get', {
      [PATH]: listed([version({ id: 'v-1', isActive: true, gateReasons: ['reason-a', 'reason-b'] })]),
    })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    expect(await screen.findByText('reason-a')).toBeVisible()
    expect(screen.getByText('reason-b')).toBeVisible()
  })

  it('given a BuiltIn version with no creator when rendered then shows the "System" label', async () => {
    answer('get', { [PATH]: listed([version({ id: 'v-1', createdBy: null })]) })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    expect(await screen.findByText(t('models.system'))).toBeVisible()
  })

  it('given an unavailable non-active version when rendered then the activate button is disabled with the unavailable reason', async () => {
    answer('get', {
      [PATH]: listed([version({ id: 'v-2', version: 1, isActive: false, available: false, status: 'Accepted' })]),
    })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    expect(await screen.findByText(t('models.cannotActivateUnavailable'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('models.activate') })).toBeDisabled()
  })

  it('given a Category model with metrics when rendered then shows the category metric labels', async () => {
    const metrics = {
      candidate: {
        validation: { microAccuracy: 0.9, macroF1: 0.8 },
        external: { microAccuracy: 0.85 },
      },
      current: {
        evaluation: {
          validation: { microAccuracy: 0.88, macroF1: 0.78 },
          external: { microAccuracy: 0.82 },
        },
      },
    } as never
    answer('get', { [PATH]: listed([version({ metrics })]) })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    expect(await screen.findByText(t('models.metric.vMicroAccuracy'))).toBeVisible()
    expect(screen.getByText(t('models.metric.vMacroF1'))).toBeVisible()
    expect(screen.getByText(t('models.metric.eMicroAccuracy'))).toBeVisible()
  })

  it('given a non-Category model (Spam) when rendered then shows the AUC and FP/FN metric labels', async () => {
    const metrics = {
      candidate: {
        validation: { auc: 0.9, f1AtThreshold: 0.8 },
        external: { falsePositives: 3, falseNegatives: 1 },
      },
      current: {
        evaluation: {
          validation: { auc: 0.88, f1AtThreshold: 0.78 },
          external: { falsePositives: 5, falseNegatives: 2 },
        },
      },
    } as never
    const resp: GetModelVersionsResponse = {
      model: 'Spam',
      activeVersionId: 'v-1',
      loadedVersionId: 'v-1',
      versions: [version({ metrics })],
    }
    answer('get', { '/admin/ml/models/Spam/versions': resp })

    renderPage(<ModelVersionsTable model="Spam" reloadKey={0} />)

    expect(await screen.findByText(t('models.metric.vAuc'))).toBeVisible()
    expect(screen.getByText(t('models.metric.vF1'))).toBeVisible()
    expect(screen.getByText(t('models.metric.eFalsePositives'))).toBeVisible()
    expect(screen.getByText(t('models.metric.eFalseNegatives'))).toBeVisible()
  })

  it('given a metric value is null when rendered then shows a dash', async () => {
    const metrics = {
      candidate: {
        validation: { microAccuracy: null, macroF1: null },
        external: { microAccuracy: null },
      },
      current: {
        evaluation: {
          validation: { microAccuracy: null, macroF1: null },
          external: { microAccuracy: null },
        },
      },
    } as never
    answer('get', { [PATH]: listed([version({ metrics })]) })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    // All metric cells render '–' for null.
    const dashes = await screen.findAllByText('–')
    expect(dashes.length).toBeGreaterThan(0)
  })

  it('given a candidate equal to current when rendered then shows the metric without a trend tone', async () => {
    const metrics = {
      candidate: { validation: { microAccuracy: 0.8, macroF1: 0.8 }, external: { microAccuracy: 0.8 } },
      current: {
        version: 1,
        evaluation: { validation: { microAccuracy: 0.8, macroF1: 0.8 }, external: { microAccuracy: 0.8 } },
      },
    } as never
    answer('get', { [PATH]: listed([version({ metrics })]) })

    const { container } = renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    await screen.findByText(t('models.metric.vMicroAccuracy'))
    expect(container.querySelector('.admin-ml__over')).toBeNull()
    expect(container.querySelector('.admin-ml__under')).toBeNull()
  })

  it('given a Category version whose candidate is worse than current when rendered then uses the over tone', async () => {
    const metrics = {
      candidate: { validation: { microAccuracy: 0.6, macroF1: 0.6 }, external: { microAccuracy: 0.6 } },
      current: {
        version: 1,
        evaluation: { validation: { microAccuracy: 0.9, macroF1: 0.9 }, external: { microAccuracy: 0.9 } },
      },
    } as never
    answer('get', { [PATH]: listed([version({ metrics })]) })

    const { container } = renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)
    await screen.findByText(t('models.metric.vMicroAccuracy'))
    expect(container.querySelector('.admin-ml__over')).not.toBeNull()
  })

  it('given a Spam model with a threshold setting when rendered then shows the threshold label', async () => {
    const metrics = {
      candidate: { validation: { auc: 0.9, f1AtThreshold: 0.8 }, external: { falsePositives: 1, falseNegatives: 1 } },
      current: {
        version: 1,
        evaluation: { validation: { auc: 0.88, f1AtThreshold: 0.78 }, external: { falsePositives: 2, falseNegatives: 2 } },
      },
    } as never
    const resp: GetModelVersionsResponse = {
      model: 'Spam',
      activeVersionId: 'v-1',
      loadedVersionId: 'v-1',
      versions: [version({ metrics, settings: { threshold: 0.5 } as never })],
    }
    answer('get', { '/admin/ml/models/Spam/versions': resp })

    renderPage(<ModelVersionsTable model="Spam" reloadKey={0} />)

    expect(await screen.findByText(t('models.metric.threshold'))).toBeVisible()
  })

  it('given a Category model with a minConfidence setting when rendered then shows the minConfidence label', async () => {
    const metrics = {
      candidate: { validation: { microAccuracy: 0.9, macroF1: 0.8 }, external: { microAccuracy: 0.85 } },
      current: {
        version: 1,
        evaluation: { validation: { microAccuracy: 0.88, macroF1: 0.78 }, external: { microAccuracy: 0.82 } },
      },
    } as never
    answer('get', { [PATH]: listed([version({ metrics, settings: { minConfidence: 0.75 } as never })]) })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    expect(await screen.findByText(t('models.metric.minConfidence'))).toBeVisible()
  })

  it('given the versions fetch aborts when unmounted then does not set an error', async () => {
    answer('get', { [PATH]: new DOMException('aborted', 'AbortError') })

    renderPage(<ModelVersionsTable model="Category" reloadKey={0} />)

    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
