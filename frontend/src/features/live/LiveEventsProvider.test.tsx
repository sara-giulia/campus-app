import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { ACCOUNT_SUSPENDED } from '../../api/suspension'
import { AuthContext, type AuthState } from '../../app/auth/AuthContext'
import type { CurrentUser } from '../../api/jwt'
import { useLiveEventsState } from './LiveEventsContext'
import { LiveEventsProvider } from './LiveEventsProvider'
import type { LiveEvent } from './liveEvents'

const readLiveEventsMock = vi.hoisted(() => vi.fn<(onOpen: () => void, onEvent: (event: LiveEvent) => void, signal: AbortSignal) => Promise<void>>())
vi.mock('./liveEvents', () => ({ readLiveEvents: readLiveEventsMock }))

const STUDENT: CurrentUser = { id: '11111111-1111-1111-1111-111111111111', email: 's@c.test', role: 'Student' }

function authState(user: CurrentUser | null): AuthState {
  return { user, login: vi.fn(), googleSignIn: vi.fn(), verifyTwoFactorCode: vi.fn(), logout: vi.fn() }
}

function wrapper(user: CurrentUser | null) {
  return ({ children }: { children: React.ReactNode }) => (
    <AuthContext.Provider value={authState(user)}>
      <LiveEventsProvider>{children}</LiveEventsProvider>
    </AuthContext.Provider>
  )
}

beforeEach(() => {
  readLiveEventsMock.mockReset()
})

afterEach(() => {
  vi.useRealTimers()
})

describe('LiveEventsProvider', () => {
  it('given no logged-in user when mounted then does not open a stream', () => {
    renderHook(() => useLiveEventsState(), { wrapper: wrapper(null) })

    expect(readLiveEventsMock).not.toHaveBeenCalled()
  })

  it('given a logged-in user when mounted then opens the stream, marks connected and forwards events', async () => {
    let onOpen: (() => void) | null = null
    let onEvent: ((event: LiveEvent) => void) | null = null
    readLiveEventsMock.mockImplementation((open, event) => {
      onOpen = open
      onEvent = event
      return new Promise(() => {})
    })

    const { result } = renderHook(() => useLiveEventsState(), { wrapper: wrapper(STUDENT) })
    const listener = vi.fn()
    act(() => {
      result.current.subscribe(listener)
    })

    await waitFor(() => expect(onOpen).not.toBeNull())
    act(() => {
      onOpen!()
    })

    expect(result.current.connected).toBe(true)
    const event: LiveEvent = { type: 'message', conversationId: 'c-1' }
    act(() => {
      onEvent!(event)
    })

    expect(listener).toHaveBeenCalledWith(event)
  })

  it('given a listener when it unsubscribes then it no longer receives events', async () => {
    let onEvent: ((event: LiveEvent) => void) | null = null
    readLiveEventsMock.mockImplementation((_open, event) => {
      onEvent = event
      return new Promise(() => {})
    })

    const { result } = renderHook(() => useLiveEventsState(), { wrapper: wrapper(STUDENT) })
    const listener = vi.fn()
    let unsubscribe: () => void = () => {}
    act(() => {
      unsubscribe = result.current.subscribe(listener)
    })

    await waitFor(() => expect(onEvent).not.toBeNull())
    act(() => {
      unsubscribe()
      onEvent!({ type: 'ping', conversationId: null })
    })

    expect(listener).not.toHaveBeenCalled()
  })

  it('given the account is suspended when the stream fails then stops retrying', async () => {
    readLiveEventsMock.mockRejectedValue(new ApiError(403, ACCOUNT_SUSPENDED, ''))

    const { result } = renderHook(() => useLiveEventsState(), { wrapper: wrapper(STUDENT) })

    await waitFor(() => expect(readLiveEventsMock).toHaveBeenCalledTimes(1))
    expect(result.current.connected).toBe(false)
  })

  it('given a transient error when the stream fails then schedules a retry', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    readLiveEventsMock.mockRejectedValue(new Error('boom'))

    renderHook(() => useLiveEventsState(), { wrapper: wrapper(STUDENT) })

    await waitFor(() => expect(readLiveEventsMock).toHaveBeenCalledTimes(1))
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2500)
    })
    await waitFor(() => expect(readLiveEventsMock).toHaveBeenCalledTimes(2))
  })

  it('given the stream was open before when it reopens then sends a reconnected event to listeners', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const captured: { onOpen: () => void; onEvent: (event: LiveEvent) => void }[] = []
    readLiveEventsMock.mockImplementation((onOpen, onEvent) => {
      captured.push({ onOpen, onEvent })
      return captured.length === 1 ? Promise.resolve() : new Promise(() => {})
    })

    const { result } = renderHook(() => useLiveEventsState(), { wrapper: wrapper(STUDENT) })
    const listener = vi.fn()
    act(() => {
      result.current.subscribe(listener)
    })

    await waitFor(() => expect(captured.length).toBe(1))
    act(() => {
      captured[0]!.onOpen()
    })

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2500)
    })
    await waitFor(() => expect(captured.length).toBe(2))
    act(() => {
      captured[1]!.onOpen()
    })

    expect(listener).toHaveBeenCalledWith({ type: 'reconnected', conversationId: null })
  })

  it('given the provider is used without an Auth context when queried then still exposes a connected flag of false', () => {
    readLiveEventsMock.mockImplementation(() => new Promise(() => {}))

    const { result } = renderHook(() => useLiveEventsState(), { wrapper: wrapper(null) })

    expect(result.current.connected).toBe(false)
  })

  it('given an abort during a retry wait when unmounted then does not fail', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    readLiveEventsMock.mockRejectedValue(new Error('boom'))

    const { unmount } = renderHook(() => useLiveEventsState(), { wrapper: wrapper(STUDENT) })

    await waitFor(() => expect(readLiveEventsMock).toHaveBeenCalledTimes(1))
    unmount()
    await act(async () => {
      await vi.advanceTimersByTimeAsync(5000)
    })
  })

  it('given the stream rejects with an AbortError when unmounted then stops retrying silently', async () => {
    readLiveEventsMock.mockRejectedValue(new DOMException('aborted', 'AbortError'))

    renderHook(() => useLiveEventsState(), { wrapper: wrapper(STUDENT) })

    await waitFor(() => expect(readLiveEventsMock).toHaveBeenCalledTimes(1))
    // No second call because isAbort(err) returns early from keepOpen.
    await new Promise((r) => setTimeout(r, 50))
    expect(readLiveEventsMock).toHaveBeenCalledTimes(1)
  })
})
