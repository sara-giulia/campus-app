import { renderHook } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { useLanguage, useT } from './LanguageContext'
import { LanguageProvider } from './LanguageProvider'

describe('useLanguage', () => {
  it('given no provider when called then throws', () => {
    expect(() => renderHook(() => useLanguage())).toThrow(/LanguageProvider/)
  })

  it('given a provider when called then returns the context value', () => {
    const wrapper = ({ children }: { children: React.ReactNode }) => <LanguageProvider>{children}</LanguageProvider>
    const { result } = renderHook(() => useLanguage(), { wrapper })
    expect(result.current.language).toBe('ro')
    expect(typeof result.current.t).toBe('function')
  })
})

describe('useT', () => {
  it('given a provider when called then returns the t function', () => {
    const wrapper = ({ children }: { children: React.ReactNode }) => <LanguageProvider>{children}</LanguageProvider>
    const { result } = renderHook(() => useT(), { wrapper })
    expect(typeof result.current).toBe('function')
    expect(typeof result.current('login.submit')).toBe('string')
  })
})
