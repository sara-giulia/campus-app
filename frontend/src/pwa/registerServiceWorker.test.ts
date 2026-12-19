import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { registerServiceWorker } from './registerServiceWorker'

describe('registerServiceWorker', () => {
  let warnSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    warnSpy = vi.spyOn(console, 'warn').mockImplementation(() => {})
  })

  afterEach(() => {
    warnSpy.mockRestore()
    Reflect.deleteProperty(navigator, 'serviceWorker')
  })

  function stubServiceWorker(register: ReturnType<typeof vi.fn>): void {
    Object.defineProperty(navigator, 'serviceWorker', {
      value: { register },
      configurable: true,
    })
  }

  it('given not production when called then does nothing', () => {
    const register = vi.fn()
    stubServiceWorker(register)

    registerServiceWorker(false)
    window.dispatchEvent(new Event('load'))

    expect(register).not.toHaveBeenCalled()
  })

  it('given serviceWorker is missing when called then does nothing', () => {
    Reflect.deleteProperty(navigator, 'serviceWorker')

    expect(() => registerServiceWorker(true)).not.toThrow()
  })

  it('given production and serviceWorker when called then registers sw.js on load', () => {
    const register = vi.fn().mockResolvedValue({})
    stubServiceWorker(register)

    registerServiceWorker(true)
    window.dispatchEvent(new Event('load'))

    expect(register).toHaveBeenCalledWith('/sw.js')
  })

  it('given register fails when called then logs the warning', async () => {
    const register = vi.fn().mockRejectedValue(new Error('boom'))
    stubServiceWorker(register)

    registerServiceWorker(true)
    window.dispatchEvent(new Event('load'))
    await Promise.resolve()
    await Promise.resolve()

    expect(warnSpy).toHaveBeenCalledWith('Service worker registration failed', expect.any(Error))
  })
})
