import { beforeEach, describe, expect, it, vi } from 'vitest'
import {
  getTokens,
  hasSession,
  onLoginInAnotherTab,
  onTokensChange,
  SESSION_KEY,
  setTokens,
  startSession,
  type Tokens,
} from './tokens'

const TOKENS: Tokens = { token: 'access-1', expiresAt: '2999-01-01T00:00:00Z' }
const OTHER: Tokens = { token: 'access-2', expiresAt: '2999-01-02T00:00:00Z' }

describe('tokens', () => {
  beforeEach(() => setTokens(null))

  it('given no session when read then returns null and false', () => {
    expect(getTokens()).toBeNull()
    expect(hasSession()).toBe(false)
  })

  it('given startSession is called then stores a marker and keeps only token and expiresAt', () => {
    const listener = vi.fn()
    const unsubscribe = onTokensChange(listener)

    startSession({ ...TOKENS, other: 'drop-me' } as unknown as Tokens)

    expect(hasSession()).toBe(true)
    expect(getTokens()).toEqual({ token: TOKENS.token, expiresAt: TOKENS.expiresAt })
    expect(listener).toHaveBeenCalledWith({ token: TOKENS.token, expiresAt: TOKENS.expiresAt })
    unsubscribe()
  })

  it('given setTokens is called when no marker exists then creates one', () => {
    expect(localStorage.getItem(SESSION_KEY)).toBeNull()

    setTokens(TOKENS)

    expect(hasSession()).toBe(true)
    expect(getTokens()).toEqual(TOKENS)
  })

  it('given a session when setTokens(null) is called then clears the marker and tokens', () => {
    setTokens(TOKENS)
    const listener = vi.fn()
    onTokensChange(listener)

    setTokens(null)

    expect(getTokens()).toBeNull()
    expect(hasSession()).toBe(false)
    expect(listener).toHaveBeenCalledWith(null)
  })

  it('given a session when setTokens is called with a new one then keeps the same marker value', () => {
    setTokens(TOKENS)
    const markerBefore = localStorage.getItem(SESSION_KEY)

    setTokens(OTHER)

    expect(localStorage.getItem(SESSION_KEY)).toBe(markerBefore)
    expect(getTokens()).toEqual(OTHER)
  })

  it('given a listener was unsubscribed when tokens change then it is not called', () => {
    const listener = vi.fn()
    const unsubscribe = onTokensChange(listener)
    unsubscribe()

    setTokens(TOKENS)

    expect(listener).not.toHaveBeenCalled()
  })

  it('given the storage event fires for another key then does nothing', () => {
    setTokens(TOKENS)
    const listener = vi.fn()
    onTokensChange(listener)

    window.dispatchEvent(new StorageEvent('storage', { key: 'another', newValue: 'x' }))

    expect(listener).not.toHaveBeenCalled()
    expect(getTokens()).toEqual(TOKENS)
  })

  it('given the session key is cleared in another tab when storage event fires then publishes null', () => {
    setTokens(TOKENS)
    const listener = vi.fn()
    onTokensChange(listener)
    localStorage.removeItem(SESSION_KEY)

    window.dispatchEvent(new StorageEvent('storage', { key: SESSION_KEY, newValue: null }))

    expect(listener).toHaveBeenCalledWith(null)
    expect(getTokens()).toBeNull()
  })

  it('given storage is cleared in another tab (key null) when storage event fires then publishes null', () => {
    setTokens(TOKENS)
    const listener = vi.fn()
    onTokensChange(listener)
    localStorage.clear()

    window.dispatchEvent(new StorageEvent('storage', { key: null, newValue: null }))

    expect(listener).toHaveBeenCalledWith(null)
    expect(getTokens()).toBeNull()
  })

  it('given a login in another tab when storage event fires then drops the in-memory token and notifies', () => {
    setTokens(TOKENS)
    const otherTabListener = vi.fn()
    onLoginInAnotherTab(otherTabListener)
    localStorage.setItem(SESSION_KEY, `${Date.now()}-${Math.random()}`)

    window.dispatchEvent(new StorageEvent('storage', { key: SESSION_KEY, newValue: 'new-marker' }))

    expect(otherTabListener).toHaveBeenCalledTimes(1)
    expect(getTokens()).toBeNull()
  })

  it('given storage event with key null but the session is still present then does nothing', () => {
    setTokens(TOKENS)
    const tokensListener = vi.fn()
    const otherTabListener = vi.fn()
    onTokensChange(tokensListener)
    onLoginInAnotherTab(otherTabListener)

    window.dispatchEvent(new StorageEvent('storage', { key: null, newValue: null }))

    expect(tokensListener).not.toHaveBeenCalled()
    expect(otherTabListener).not.toHaveBeenCalled()
    expect(getTokens()).toEqual(TOKENS)
  })

  it('given an unsubscribed login-in-another-tab listener when a tab login happens then it is not called', () => {
    const listener = vi.fn()
    const unsubscribe = onLoginInAnotherTab(listener)
    unsubscribe()
    localStorage.setItem(SESSION_KEY, 'other')

    window.dispatchEvent(new StorageEvent('storage', { key: SESSION_KEY, newValue: 'new-marker' }))

    expect(listener).not.toHaveBeenCalled()
  })
})
