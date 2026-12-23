import { renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { answer, api } from '../../test/apiClient'
import { createPickupPoint, reloadPickupPoints, updatePickupPoint, usePickupPoints } from './pickupPoints'
import type { PickupPoint } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const ONE: PickupPoint = { id: 'pp-1', name: 'Loc', kind: 'Library', latitude: 1, longitude: 2, isActive: true }

describe('usePickupPoints', () => {
  it('given fresh=true when the hook mounts then reloads the list', async () => {
    answer('get', { '/pickup-points': { items: [ONE], count: 1 } })

    const { result } = renderHook(() => usePickupPoints({ fresh: true }))

    await waitFor(() => expect(result.current.points.length).toBe(1))
  })

  it('given findById when asked for a known id then returns the point', async () => {
    answer('get', { '/pickup-points': { items: [ONE], count: 1 } })
    const { result } = renderHook(() => usePickupPoints({ fresh: true }))
    await waitFor(() => expect(result.current.points.length).toBe(1))

    expect(result.current.findById('pp-1')).toEqual(ONE)
    expect(result.current.findById(null)).toBeNull()
    expect(result.current.findById(undefined)).toBeNull()
    expect(result.current.findById('missing')).toBeNull()
  })
})

describe('createPickupPoint / updatePickupPoint', () => {
  it('given createPickupPoint when called then POSTs to /pickup-points', async () => {
    vi.mocked(api.post).mockResolvedValue({ id: 'pp-new' })
    await createPickupPoint({ name: 'X', kind: 'Library', latitude: 1, longitude: 2, isActive: true })
    expect(api.post).toHaveBeenCalledWith('/pickup-points', expect.any(Object))
  })

  it('given updatePickupPoint when called then PUTs to /pickup-points/:id', async () => {
    vi.mocked(api.put).mockResolvedValue(undefined)
    await updatePickupPoint('pp-1', { name: 'X', kind: 'Library', latitude: 1, longitude: 2, isActive: true })
    expect(api.put).toHaveBeenCalledWith('/pickup-points/pp-1', expect.any(Object))
  })

  it('given reload fails when called then stores the error in the snapshot', async () => {
    vi.mocked(api.get).mockRejectedValueOnce(new Error('down'))
    await reloadPickupPoints({ includeInactive: true })
    const { result } = renderHook(() => usePickupPoints({ includeInactive: true }))
    await waitFor(() => expect(result.current.error).toBeTruthy())
    // Clear the state so the shared snapshot's error does not leak into other tests.
    answer('get', { '/pickup-points': { items: [], count: 0 }, '/pickup-points?includeInactive=true': { items: [], count: 0 } })
    await reloadPickupPoints()
    await reloadPickupPoints({ includeInactive: true })
  })

  it('given two reloadPickupPoints in flight when the second starts then it waits for the first', async () => {
    let resolveFirst: ((value: unknown) => void) | null = null
    vi.mocked(api.get).mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolveFirst = (v) => resolve(v)
        }),
    )
    vi.mocked(api.get).mockResolvedValueOnce({ items: [ONE], count: 1 })

    const first = reloadPickupPoints()
    const second = reloadPickupPoints()

    resolveFirst!({ items: [], count: 0 })
    await first
    await second

    expect(vi.mocked(api.get).mock.calls.length).toBeGreaterThanOrEqual(2)
  })

  it('given a request already in flight when startLoading is called again then it does not re-fetch', async () => {
    let resolveFirst: ((value: unknown) => void) | null = null
    vi.mocked(api.get).mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolveFirst = (v) => resolve(v)
        }),
    )

    // The first renderHook kicks off a fetch that stays pending; the second mount's startLoading sees
    // inFlight and returns without making another request.
    const first = renderHook(() => usePickupPoints({ fresh: true }))
    const second = renderHook(() => usePickupPoints({ fresh: true }))

    expect(vi.mocked(api.get).mock.calls.length).toBe(1)
    resolveFirst!({ items: [ONE], count: 1 })
    await waitFor(() => expect(first.result.current.points.length).toBe(1))
    await waitFor(() => expect(second.result.current.points.length).toBe(1))
  })

  it('given a loaded snapshot with matching includeInactive and fresh=false when mounted then skips the fetch', async () => {
    // First load so the module snapshot is `loaded: true, includeInactive: false`.
    vi.mocked(api.get).mockResolvedValueOnce({ items: [ONE], count: 1 })
    await reloadPickupPoints()

    const before = vi.mocked(api.get).mock.calls.length
    // Second mount does NOT pass fresh and matches includeInactive=false, so the loaded-and-fresh
    // guard short-circuits.
    const { result } = renderHook(() => usePickupPoints())

    expect(result.current.loaded).toBe(true)
    expect(vi.mocked(api.get).mock.calls.length).toBe(before)
  })
})
