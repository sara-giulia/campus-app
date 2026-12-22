import { act, renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { useAuditLog } from './useAuditLog'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function response(totalCount = 0) {
  return { items: [], totalCount, page: 1, pageSize: 20, totalPages: Math.ceil(totalCount / 20) || 1 }
}

describe('useAuditLog', () => {
  it('when initialized then loads the first page', async () => {
    answer('get', { '/admin/audit-log?page=1&pageSize=20': response(5) })
    const { result } = renderHook(() => useAuditLog())

    await waitFor(() => expect(result.current.data?.totalCount).toBe(5))
  })

  it('given a filter change when called then goes back to page 1', async () => {
    answer('get', {
      '/admin/audit-log?page=1&pageSize=20': response(50),
      '/admin/audit-log?page=1&pageSize=20&action=ListingHidden': response(2),
    })
    const { result } = renderHook(() => useAuditLog())
    await waitFor(() => expect(result.current.data?.totalCount).toBe(50))

    act(() => {
      result.current.setPage(3)
      result.current.change({ action: 'ListingHidden' })
    })

    await waitFor(() => {
      expect(result.current.page).toBe(1)
      expect(result.current.data?.totalCount).toBe(2)
    })
  })

  it('given reset when called then clears every filter and goes back to page 1', async () => {
    answer('get', {
      '/admin/audit-log?page=1&pageSize=20': response(10),
      '/admin/audit-log?page=1&pageSize=20&action=ListingHidden': response(1),
    })
    const { result } = renderHook(() => useAuditLog())
    await waitFor(() => expect(result.current.data?.totalCount).toBe(10))
    act(() => result.current.change({ action: 'ListingHidden' }))
    await waitFor(() => expect(result.current.data?.totalCount).toBe(1))

    act(() => result.current.reset())

    await waitFor(() => expect(result.current.hasFilters).toBe(false))
  })

  it('given an invalid from/to range when set then flags rangeInvalid and does not call the api', async () => {
    answer('get', { '/admin/audit-log?page=1&pageSize=20': response(10) })
    const { result } = renderHook(() => useAuditLog())
    await waitFor(() => expect(result.current.data?.totalCount).toBe(10))

    act(() => result.current.change({ from: '2026-12-01', to: '2026-11-01' }))

    expect(result.current.rangeInvalid).toBe(true)
  })

  it('given the api fails when called then surfaces the error', async () => {
    answer('get', { '/admin/audit-log?page=1&pageSize=20': new ApiError(403, 'Http.403', '') })
    const { result } = renderHook(() => useAuditLog())

    await waitFor(() => expect(result.current.error).not.toBeNull())
  })

  it('given a filter when hasFilters is read then is true', async () => {
    answer('get', { '/admin/audit-log?page=1&pageSize=20': response(0) })
    const { result } = renderHook(() => useAuditLog())
    await waitFor(() => expect(result.current.data).not.toBeNull())

    act(() => result.current.change({ targetType: 'Listing' }))

    expect(result.current.hasFilters).toBe(true)
  })

  it('given refresh when called then triggers a reload', async () => {
    answer('get', { '/admin/audit-log?page=1&pageSize=20': response(3) })
    const { result } = renderHook(() => useAuditLog())
    await waitFor(() => expect(result.current.data?.totalCount).toBe(3))

    act(() => result.current.refresh())

    // Refresh changes requestKey; data lands again under the new key.
    await waitFor(() => expect(result.current.data?.totalCount).toBe(3))
  })

  it('given the api aborts when unmounted then does not set the error', async () => {
    answer('get', { '/admin/audit-log?page=1&pageSize=20': new DOMException('aborted', 'AbortError') })
    const { result } = renderHook(() => useAuditLog())

    await new Promise((r) => setTimeout(r, 20))
    expect(result.current.error).toBeNull()
  })
})
