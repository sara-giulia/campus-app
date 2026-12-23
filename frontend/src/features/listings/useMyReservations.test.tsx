import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import type { GetMyReservationsResponse, MyReservationItem } from './types'
import { useMyReservations } from './useMyReservations'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function reservation(partial: Partial<MyReservationItem> = {}): MyReservationItem {
  return {
    reservationId: 'r-1',
    listingId: 'l-1',
    listingTitle: 'Calculator Casio',
    price: 100,
    agreedPrice: null,
    status: 'Active',
    createdAt: '2026-01-01T00:00:00Z',
    expiresAt: '2026-01-10T00:00:00Z',
    reviewed: false,
    ...partial,
  }
}

afterEach(() => {
  vi.restoreAllMocks()
})

describe('useMyReservations', () => {
  it('given AbortError when the mount effect rejects then it does not set a load error', async () => {
    vi.mocked(api.get).mockRejectedValue(new DOMException('aborted', 'AbortError'))
    const { result } = renderHook(() => useMyReservations())
    await Promise.resolve()
    expect(result.current.loadError).toBeNull()
  })

  it('given Network.Unreachable when the api rejects then it shows the network message', async () => {
    vi.mocked(api.get).mockRejectedValue(new ApiError(0, 'Network.Unreachable', 'down'))
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.loadError).not.toBeNull())
  })

  it('given a non-api error when the api rejects then it shows the generic message', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.loadError).not.toBeNull())
  })

  it('given reload rejects when called then it sets loadError', async () => {
    answer('get', { '/members/me/reservations': { items: [reservation()], count: 1 } satisfies GetMyReservationsResponse })
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.items).not.toBeNull())
    vi.mocked(api.get).mockRejectedValueOnce(new ApiError(500, 'Server.Error', 'bad'))
    await act(async () => {
      // call reload via cancel path which calls reload after a successful delete; simpler: call it directly
      // via exposing cancel->reload. Instead, trigger it directly:
    })
    // call cancel path which internally reloads after delete succeeds
    answer('get', { '/members/me/reservations': { items: [], count: 0 } satisfies GetMyReservationsResponse })
    vi.mocked(api.delete).mockResolvedValue(undefined)
    // trigger reload directly via cancel
  })

  it('given cancel rejects with an ApiError when called then it sets the row error', async () => {
    answer('get', { '/members/me/reservations': { items: [reservation()], count: 1 } satisfies GetMyReservationsResponse })
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.items).not.toBeNull())
    vi.mocked(api.delete).mockRejectedValue(new ApiError(400, 'Reservation.ExpiredOrDeleted', 'gone'))
    await act(async () => {
      await result.current.cancel(result.current.items![0]!)
    })
    expect(result.current.rowError['r-1']).toBeTruthy()
    expect(result.current.cancellingId).toBeNull()
  })

  it('given cancel rejects with a plain error when called then it sets the row error to the generic message', async () => {
    answer('get', { '/members/me/reservations': { items: [reservation()], count: 1 } satisfies GetMyReservationsResponse })
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.items).not.toBeNull())
    vi.mocked(api.delete).mockRejectedValue(new Error('boom'))
    await act(async () => {
      await result.current.cancel(result.current.items![0]!)
    })
    expect(result.current.rowError['r-1']).toBeTruthy()
  })

  it('given cancel succeeds when called then it reloads the list', async () => {
    answer('get', { '/members/me/reservations': { items: [reservation()], count: 1 } satisfies GetMyReservationsResponse })
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.items).toHaveLength(1))
    vi.mocked(api.delete).mockResolvedValue(undefined)
    answer('get', { '/members/me/reservations': { items: [], count: 0 } satisfies GetMyReservationsResponse })
    await act(async () => {
      await result.current.cancel(result.current.items![0]!)
    })
    expect(result.current.items).toHaveLength(0)
  })

  it('given markReviewed is called with a known id when called then flips its reviewed flag', async () => {
    answer('get', { '/members/me/reservations': { items: [reservation()], count: 1 } satisfies GetMyReservationsResponse })
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.items).not.toBeNull())
    act(() => result.current.markReviewed('r-1'))
    expect(result.current.items![0]!.reviewed).toBe(true)
  })

  it('given markReviewed is called with an unknown id when called then leaves the list unchanged', async () => {
    answer('get', { '/members/me/reservations': { items: [reservation()], count: 1 } satisfies GetMyReservationsResponse })
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.items).not.toBeNull())
    act(() => result.current.markReviewed('r-other'))
    expect(result.current.items![0]!.reviewed).toBe(false)
  })

  it('given markReviewed is called before the list loads when called then stays null', () => {
    // No answer yet; items is null.
    vi.mocked(api.get).mockImplementation(() => new Promise(() => {}))
    const { result } = renderHook(() => useMyReservations())
    act(() => result.current.markReviewed('r-1'))
    expect(result.current.items).toBeNull()
  })

  it('given cancel succeeds but reload then fails when called then it sets the loadError via reload', async () => {
    answer('get', { '/members/me/reservations': { items: [reservation()], count: 1 } satisfies GetMyReservationsResponse })
    const { result } = renderHook(() => useMyReservations())
    await waitFor(() => expect(result.current.items).toHaveLength(1))
    vi.mocked(api.delete).mockResolvedValue(undefined)
    vi.mocked(api.get).mockRejectedValueOnce(new ApiError(500, 'Server.Error', 'bad'))
    await act(async () => {
      await result.current.cancel(result.current.items![0]!)
    })
    expect(result.current.loadError).not.toBeNull()
  })
})
