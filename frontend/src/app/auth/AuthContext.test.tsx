import { renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { AuthContext, useAuth, type AuthState } from './AuthContext'

describe('useAuth', () => {
  it('given no provider when called then throws', () => {
    expect(() => renderHook(() => useAuth())).toThrow(/AuthProvider/)
  })

  it('given a provider when called then returns the context value', () => {
    const state: AuthState = {
      user: { id: '1', email: 'a@b.ro', role: 'Student' },
      login: vi.fn(),
      googleSignIn: vi.fn(),
      verifyTwoFactorCode: vi.fn(),
      logout: vi.fn(),
    }
    const wrapper = ({ children }: { children: React.ReactNode }) => <AuthContext.Provider value={state}>{children}</AuthContext.Provider>
    const { result } = renderHook(() => useAuth(), { wrapper })
    expect(result.current).toBe(state)
  })
})
