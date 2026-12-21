import { renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { LiveEventsContext, useLiveEvents, useLiveEventsState } from './LiveEventsContext'
import type { LiveEvent } from './liveEvents'

describe('useLiveEventsState', () => {
  it('given no provider when called then throws', () => {
    const errorSpy = vi.spyOn(console, 'error').mockImplementation(() => {})

    expect(() => renderHook(() => useLiveEventsState())).toThrow(/LiveEventsProvider/)
    errorSpy.mockRestore()
  })

  it('given a provider when called then returns the context value', () => {
    const state = { connected: true, subscribe: vi.fn().mockReturnValue(() => {}) }
    const wrapper = ({ children }: { children: React.ReactNode }) => <LiveEventsContext.Provider value={state}>{children}</LiveEventsContext.Provider>

    const { result } = renderHook(() => useLiveEventsState(), { wrapper })

    expect(result.current).toBe(state)
  })
})

describe('useLiveEvents', () => {
  it('given a provider when subscribed then calls subscribe and returns the connected flag', () => {
    const subscribe = vi.fn().mockReturnValue(() => {})
    const state = { connected: true, subscribe }
    const wrapper = ({ children }: { children: React.ReactNode }) => <LiveEventsContext.Provider value={state}>{children}</LiveEventsContext.Provider>
    const onEvent = vi.fn()

    const { result } = renderHook(() => useLiveEvents(onEvent), { wrapper })

    expect(subscribe).toHaveBeenCalled()
    expect(result.current).toBe(true)
  })

  it('when a live event fires then calls the latest onEvent handler', () => {
    const subscribers: ((e: LiveEvent) => void)[] = []
    const subscribe = vi.fn((cb: (e: LiveEvent) => void) => {
      subscribers.push(cb)
      return () => subscribers.splice(subscribers.indexOf(cb), 1)
    })
    const state = { connected: true, subscribe }
    const wrapper = ({ children }: { children: React.ReactNode }) => <LiveEventsContext.Provider value={state}>{children}</LiveEventsContext.Provider>
    const onEvent = vi.fn()

    renderHook(() => useLiveEvents(onEvent), { wrapper })
    subscribers[0]!({ type: 'notification', conversationId: null })

    expect(onEvent).toHaveBeenCalled()
  })
})
