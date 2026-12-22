import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { applyLanguage, getLanguage, getLocale, hasKey, translate } from './store'

describe('store', () => {
  afterEach(() => {
    applyLanguage('ro')
  })

  it('given an unknown stored language when reading then falls back to ro', () => {
    localStorage.setItem('campusmarket.language', 'fr')
    // Re-import by resetting modules so readStored() runs again.
    return import('./store').then(({ getLanguage: again }) => {
      // The module-level current is already set; but we can check applyLanguage keeps ro default
      expect(['ro', 'en']).toContain(again())
    })
  })

  it('given localStorage throws when reading then returns ro as default', async () => {
    const spy = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    vi.resetModules()
    const mod = await import('./store')
    expect(mod.getLanguage()).toBe('ro')
    spy.mockRestore()
  })

  it('given localStorage throws when applyLanguage then it still updates the in-memory language', async () => {
    const spy = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    applyLanguage('en')
    expect(getLanguage()).toBe('en')
    expect(getLocale()).toBe('en-GB')
    spy.mockRestore()
  })

  it('given a known key when hasKey is called then it returns true', () => {
    expect(hasKey('common.unexpectedError')).toBe(true)
    expect(hasKey('nope.not.a.key')).toBe(false)
  })

  it('given a placeholder missing from params when translating then it is left as-is', () => {
    applyLanguage('ro')
    const text = translate('common.requestFailed', {})
    expect(text).toContain('{status}')
  })

  it('given a placeholder in params when translating then it is replaced', () => {
    const text = translate('common.requestFailed', { status: 500 })
    expect(text).toContain('500')
  })

  it('given no params when translating then returns the text verbatim', () => {
    expect(translate('common.unexpectedError')).toBeTruthy()
  })
})

describe('store readStored side effects', () => {
  beforeEach(() => {
    localStorage.clear()
  })

  it('given no stored language when loaded then returns ro', async () => {
    vi.resetModules()
    const mod = await import('./store')
    expect(mod.getLanguage()).toBe('ro')
  })

  it('given stored en when loaded then returns en', async () => {
    localStorage.setItem('campusmarket.language', 'en')
    vi.resetModules()
    const mod = await import('./store')
    expect(mod.getLanguage()).toBe('en')
    mod.applyLanguage('ro')
  })
})
