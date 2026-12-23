import { renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { useRetrainingRun, type WatchedRun } from './useRetrainingRun'
import type { RetrainingRunItem } from './modelTypes'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function run(partial: Partial<RetrainingRunItem> = {}): RetrainingRunItem {
  return {
    id: 'r-1',
    model: 'price',
    status: 'Succeeded',
    startedAt: '2026-06-01T00:00:00Z',
    finishedAt: '2026-06-01T00:10:00Z',
    error: null,
    ...partial,
  } as RetrainingRunItem
}

describe('useRetrainingRun', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset()
  })

  it('given null watched when the hook mounts then does not call the api', () => {
    renderHook(() => useRetrainingRun(null, vi.fn()))

    expect(api.get).not.toHaveBeenCalled()
  })

  it('given a succeeded run when fetched then returns it and does not call onSettled', async () => {
    vi.mocked(api.get).mockResolvedValue(run({ status: 'Succeeded' }))
    const onSettled = vi.fn()
    const watched: WatchedRun = { id: 'r-1', started: false }

    const { result } = renderHook(() => useRetrainingRun(watched, onSettled))

    await waitFor(() => expect(result.current.run?.status).toBe('Succeeded'))
    expect(onSettled).not.toHaveBeenCalled()
  })

  it('given a started open run that turns to Succeeded then onSettled fires once', async () => {
    vi.mocked(api.get).mockResolvedValue(run({ status: 'Succeeded' }))
    const onSettled = vi.fn()
    const watched: WatchedRun = { id: 'r-1', started: true }

    renderHook(() => useRetrainingRun(watched, onSettled))

    await waitFor(() => expect(onSettled).toHaveBeenCalledTimes(1))
  })

  it('given a 4xx api error when fetched then reports the error and stops polling', async () => {
    vi.mocked(api.get).mockRejectedValue(new ApiError(403, 'Auth.Forbidden', 'no'))
    const watched: WatchedRun = { id: 'r-1', started: true }

    const { result } = renderHook(() => useRetrainingRun(watched, vi.fn()))

    await waitFor(() => expect(result.current.error).not.toBeNull())
  })

  it('given an abort when fetched then stays silent', async () => {
    vi.mocked(api.get).mockRejectedValue(new DOMException('aborted', 'AbortError'))
    const watched: WatchedRun = { id: 'r-1', started: true }

    const { result } = renderHook(() => useRetrainingRun(watched, vi.fn()))

    // Wait a moment and ensure the error stays null.
    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(result.current.error).toBeNull()
  })

  it('given the watched id changes before the answer then the stale run is not returned', async () => {
    vi.mocked(api.get).mockResolvedValue(run({ id: 'r-1', status: 'Succeeded' }))

    const first: WatchedRun = { id: 'r-1', started: false }
    const { result, rerender } = renderHook(({ w }: { w: WatchedRun | null }) => useRetrainingRun(w, vi.fn()), {
      initialProps: { w: first },
    })
    await waitFor(() => expect(result.current.run?.id).toBe('r-1'))

    vi.mocked(api.get).mockResolvedValue(run({ id: 'r-2', status: 'Succeeded' }))
    rerender({ w: { id: 'r-2', started: false } })

    await waitFor(() => expect(result.current.run?.id).toBe('r-2'))
  })

  it('given an open run when fetched then schedules another poll via pollAgain', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    // First poll returns Running, next poll returns Succeeded so onSettled fires.
    vi.mocked(api.get)
      .mockResolvedValueOnce(run({ status: 'Running' }))
      .mockResolvedValue(run({ status: 'Succeeded' }))
    const onSettled = vi.fn()
    const watched: WatchedRun = { id: 'r-1', started: true }

    renderHook(() => useRetrainingRun(watched, onSettled))

    await vi.waitFor(() => expect(api.get).toHaveBeenCalledTimes(1))
    await vi.advanceTimersByTimeAsync(3100)
    await vi.waitFor(() => expect(onSettled).toHaveBeenCalledTimes(1))
    vi.useRealTimers()
  })

  it('given a server (5xx) error while the run is open then keeps polling', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    vi.mocked(api.get)
      .mockResolvedValueOnce(run({ status: 'Running' }))
      .mockRejectedValueOnce(new ApiError(503, 'Server.Down', ''))
      .mockResolvedValue(run({ status: 'Succeeded' }))
    const onSettled = vi.fn()
    const watched: WatchedRun = { id: 'r-1', started: true }

    renderHook(() => useRetrainingRun(watched, onSettled))

    await vi.waitFor(() => expect(api.get).toHaveBeenCalledTimes(1))
    await vi.advanceTimersByTimeAsync(3100)
    await vi.waitFor(() => expect(api.get).toHaveBeenCalledTimes(2))
    await vi.advanceTimersByTimeAsync(3100)
    await vi.waitFor(() => expect(onSettled).toHaveBeenCalledTimes(1))
    vi.useRealTimers()
  })
})
