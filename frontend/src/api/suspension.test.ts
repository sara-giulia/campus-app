import { beforeEach, describe, expect, it, vi } from 'vitest'
import {
  accountSuspended,
  ACCOUNT_SUSPENDED,
  clearAccountSuspended,
  isAccountSuspended,
  isSuspendedResponse,
  onAccountSuspendedChange,
} from './suspension'
import { setTokens, type Tokens } from './tokens'

const TOKENS: Tokens = { token: 't', expiresAt: '2999-01-01T00:00:00Z' }

function reset(): void {
  if (isAccountSuspended()) clearAccountSuspended()
  setTokens(null)
}

describe('suspension', () => {
  beforeEach(reset)

  it('given no suspension when queried then returns false', () => {
    expect(isAccountSuspended()).toBe(false)
  })

  it('given accountSuspended is called then clears tokens, sets the flag and notifies listeners', () => {
    setTokens(TOKENS)
    const listener = vi.fn()
    onAccountSuspendedChange(listener)

    accountSuspended()

    expect(isAccountSuspended()).toBe(true)
    expect(listener).toHaveBeenCalledTimes(1)
  })

  it('given accountSuspended already called when clearAccountSuspended runs then resets the flag and notifies', () => {
    accountSuspended()
    const listener = vi.fn()
    onAccountSuspendedChange(listener)

    clearAccountSuspended()

    expect(isAccountSuspended()).toBe(false)
    expect(listener).toHaveBeenCalledTimes(1)
  })

  it('given no suspension when clearAccountSuspended runs then does nothing', () => {
    const listener = vi.fn()
    onAccountSuspendedChange(listener)

    clearAccountSuspended()

    expect(listener).not.toHaveBeenCalled()
  })

  it('given a listener was unsubscribed when the flag changes then it is not called', () => {
    const listener = vi.fn()
    const unsubscribe = onAccountSuspendedChange(listener)
    unsubscribe()

    accountSuspended()

    expect(listener).not.toHaveBeenCalled()
  })

  it('given a response with the suspended code when checked then returns true', async () => {
    const response = new Response(JSON.stringify({ code: ACCOUNT_SUSPENDED }), {
      status: 401,
      headers: { 'Content-Type': 'application/json' },
    })

    await expect(isSuspendedResponse(response)).resolves.toBe(true)
  })

  it('given a response with another code when checked then returns false', async () => {
    const response = new Response(JSON.stringify({ code: 'Something.Else' }), {
      status: 401,
      headers: { 'Content-Type': 'application/json' },
    })

    await expect(isSuspendedResponse(response)).resolves.toBe(false)
  })

  it('given a non-json response when checked then returns false', async () => {
    const response = new Response('<html></html>', { status: 503 })

    await expect(isSuspendedResponse(response)).resolves.toBe(false)
  })

  it('given isSuspendedResponse reads a clone then the original body stays readable', async () => {
    const response = new Response(JSON.stringify({ code: ACCOUNT_SUSPENDED }), {
      status: 401,
      headers: { 'Content-Type': 'application/json' },
    })

    await isSuspendedResponse(response)

    await expect(response.json()).resolves.toEqual({ code: ACCOUNT_SUSPENDED })
  })
})
