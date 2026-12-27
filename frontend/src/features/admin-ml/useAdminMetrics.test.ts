import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { useAdminMetrics } from './useAdminMetrics'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function metricsBody() {
  return {
    requestCount: 100,
    errorCount: 2,
    errorRate: 0.02,
    uptimeSeconds: 123,
    endpoints: [
      { route: 'GET /listings', requests: 50, errors: 1, p95Ms: 10 },
      { route: 'OPTIONS /listings', requests: 5, errors: 0, p95Ms: 1 },
    ],
    machineLearning: { predictions: [] },
  }
}

describe('useAdminMetrics', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset()
  })

  it('given the api answers when the hook mounts then returns the data sorted with OPTIONS hidden', async () => {
    vi.mocked(api.get).mockResolvedValue(metricsBody())

    const { result } = renderHook(() => useAdminMetrics())

    await waitFor(() => expect(result.current.loading).toBe(false))
    expect(result.current.sorted.length).toBe(1)
    expect(result.current.sorted[0]!.route).toBe('GET /listings')
  })

  it('given showOptions when toggled then the sorted view includes OPTIONS routes', async () => {
    vi.mocked(api.get).mockResolvedValue(metricsBody())

    const { result } = renderHook(() => useAdminMetrics())
    await waitFor(() => expect(result.current.loading).toBe(false))
    act(() => {
      result.current.setShowOptions(true)
    })

    expect(result.current.sorted.length).toBe(2)
  })

  it('given refresh when called then triggers a new fetch', async () => {
    vi.mocked(api.get).mockResolvedValue(metricsBody())

    const { result } = renderHook(() => useAdminMetrics())
    await waitFor(() => expect(result.current.loading).toBe(false))
    act(() => {
      result.current.refresh()
    })

    await waitFor(() => expect(vi.mocked(api.get).mock.calls.length).toBeGreaterThan(1))
  })

  it('given the api aborts when the hook mounts then stays silent', async () => {
    vi.mocked(api.get).mockRejectedValue(new DOMException('aborted', 'AbortError'))

    const { result } = renderHook(() => useAdminMetrics())

    // Abort is swallowed; loading may remain true. Just assert error stays null.
    await new Promise((r) => setTimeout(r, 20))
    expect(result.current.error).toBeNull()
  })

  it('given the api answers with a body that is not a snapshot when fetched then sets an error', async () => {
    vi.mocked(api.get).mockResolvedValue({ unexpected: true })

    const { result } = renderHook(() => useAdminMetrics())

    await waitFor(() => expect(result.current.error).not.toBeNull())
  })

  it('given the api fails when fetched then sets a formatted error', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))

    const { result } = renderHook(() => useAdminMetrics())

    await waitFor(() => expect(result.current.error).not.toBeNull())
  })

  it('given showOptions true when the hook sorts then keeps OPTIONS routes in the view', async () => {
    vi.mocked(api.get).mockResolvedValue(metricsBody())

    const { result } = renderHook(() => useAdminMetrics())
    await waitFor(() => expect(result.current.loading).toBe(false))
    act(() => {
      result.current.setShowOptions(true)
    })

    expect(result.current.sorted.map((e) => e.route)).toContain('OPTIONS /listings')
  })

  it('given showOptions false when the hook sorts then hides OPTIONS routes', async () => {
    vi.mocked(api.get).mockResolvedValue(metricsBody())

    const { result } = renderHook(() => useAdminMetrics())
    await waitFor(() => expect(result.current.loading).toBe(false))

    expect(result.current.sorted.map((e) => e.route)).not.toContain('OPTIONS /listings')
  })

  it('given an endpoint missing the sort metric when sorted then uses -1 as the nullish fallback', async () => {
    const body = metricsBody()
    // Second endpoint lacks the requests count: the sort's `?? -1` fallback kicks in for it.
    body.endpoints = [
      { route: 'GET /listings', requests: 10, errors: 0, p95Ms: 5 },
      { route: 'GET /favorites', requests: null, errors: null, p95Ms: null } as unknown as (typeof body.endpoints)[number],
    ]
    vi.mocked(api.get).mockResolvedValue(body)

    const { result } = renderHook(() => useAdminMetrics())

    await waitFor(() => expect(result.current.loading).toBe(false))
    expect(result.current.sorted.map((e) => e.route)).toEqual(['GET /listings', 'GET /favorites'])
  })
})
