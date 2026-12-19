import { renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { UnreadMessagesContext, useUnreadMessages } from './UnreadMessagesContext'

describe('useUnreadMessages', () => {
  it('given no provider when called then throws', () => {
    const errorSpy = vi.spyOn(console, 'error').mockImplementation(() => {})

    expect(() => renderHook(() => useUnreadMessages())).toThrow(/UnreadMessagesProvider/)
    errorSpy.mockRestore()
  })

  it('given a provider when called then returns the context value', () => {
    const state = { unreadMessages: 5, refresh: vi.fn() }
    const wrapper = ({ children }: { children: React.ReactNode }) => <UnreadMessagesContext.Provider value={state}>{children}</UnreadMessagesContext.Provider>

    const { result } = renderHook(() => useUnreadMessages(), { wrapper })

    expect(result.current).toBe(state)
  })
})
