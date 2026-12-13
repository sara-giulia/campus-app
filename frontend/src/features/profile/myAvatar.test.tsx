import { render, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { setMyAvatar, useMyAvatar } from './myAvatar'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('useMyAvatar', () => {
  beforeEach(() => {
    setMyAvatar('reset', null)
    vi.mocked(api.get).mockResolvedValue({ avatarUrl: null })
  })

  it('given no userId when the hook mounts then returns null and skips the api call', () => {
    const { result } = renderHook(() => useMyAvatar(undefined))

    expect(result.current).toBeNull()
    expect(api.get).not.toHaveBeenCalled()
  })

  it('given a userId when the hook mounts then fetches /members/me and stores the avatar url', async () => {
    vi.mocked(api.get).mockResolvedValue({ avatarUrl: '/x.png' })

    const { result } = renderHook(() => useMyAvatar('u-1'))

    await waitFor(() => expect(result.current).toBe('/x.png'))
    expect(api.get).toHaveBeenCalledWith('/members/me', expect.anything())
  })

  it('given the api rejects when the hook mounts then the value stays at the initial state', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('down'))

    const { result } = renderHook(() => useMyAvatar('u-2'))

    await waitFor(() => expect(api.get).toHaveBeenCalled())
    expect(result.current).toBeNull()
  })

  it('given setMyAvatar is called with a different userId then the hook still returns null', async () => {
    vi.mocked(api.get).mockResolvedValue({ avatarUrl: '/a.png' })
    const { result } = renderHook(() => useMyAvatar('u-current'))
    await waitFor(() => expect(result.current).toBe('/a.png'))

    setMyAvatar('other-user', '/b.png')

    await waitFor(() => expect(result.current).toBeNull())
  })

  it('given two mounted hooks for the same user when setMyAvatar fires then both see the new value', async () => {
    vi.mocked(api.get).mockResolvedValue({ avatarUrl: null })
    const first = renderHook(() => useMyAvatar('u-3'))
    const second = renderHook(() => useMyAvatar('u-3'))
    // Let the initial effect resolve before mutating the shared state.
    await waitFor(() => expect(api.get).toHaveBeenCalled())

    setMyAvatar('u-3', '/c.png')

    await waitFor(() => expect(first.result.current).toBe('/c.png'))
    expect(second.result.current).toBe('/c.png')
  })

  it('given the hook unmounts quickly then the abort is sent', async () => {
    const abortSpy = vi.fn()
    vi.mocked(api.get).mockImplementation((_path, options?: { signal?: AbortSignal }) => {
      options?.signal?.addEventListener('abort', abortSpy)
      return new Promise(() => {})
    })

    const { unmount } = renderHook(() => useMyAvatar('u-4'))
    unmount()

    expect(abortSpy).toHaveBeenCalled()
  })

  // Smoke test: just ensure the module can be imported and the component rendering works for subscribe.
  it('renders a consumer without errors', () => {
    function Consumer() {
      const value = useMyAvatar('u-render')
      return <span>{value ?? 'none'}</span>
    }
    const { getByText } = render(<Consumer />)
    expect(getByText('none')).toBeInTheDocument()
  })
})
