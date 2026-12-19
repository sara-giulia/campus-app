import { renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { NotificationsContext, useNotifications } from './NotificationsContext'

describe('useNotifications', () => {
  it('given no provider when called then throws', () => {
    const errorSpy = vi.spyOn(console, 'error').mockImplementation(() => {})

    expect(() => renderHook(() => useNotifications())).toThrow(/NotificationsProvider/)
    errorSpy.mockRestore()
  })

  it('given a provider when called then returns the context value', () => {
    const state = { unreadCount: 3, refresh: vi.fn(), setOpenConversationListing: vi.fn() }
    const wrapper = ({ children }: { children: React.ReactNode }) => <NotificationsContext.Provider value={state}>{children}</NotificationsContext.Provider>

    const { result } = renderHook(() => useNotifications(), { wrapper })

    expect(result.current).toBe(state)
  })
})
