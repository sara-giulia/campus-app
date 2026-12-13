import { afterEach, describe, expect, it, vi } from 'vitest'
import { AUTH_HEADERS, withSessionLock } from './session'

describe('session', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('exports the CSRF guard header', () => {
    expect(AUTH_HEADERS).toEqual({ 'X-CampusMarket-Auth': '1' })
  })

  it('given the browser has the Web Locks API when a task runs then the lock is requested', async () => {
    const task = vi.fn().mockResolvedValue('done')
    const request = vi.fn((_name: string, callback: () => Promise<string>) => callback())
    vi.stubGlobal('navigator', { locks: { request } })

    const result = await withSessionLock(task)

    expect(result).toBe('done')
    expect(request).toHaveBeenCalledWith('campusmarket.session', task)
  })

  it('given no Web Locks API when a task runs then it is called directly', async () => {
    const task = vi.fn().mockResolvedValue('plain')
    vi.stubGlobal('navigator', {})

    const result = await withSessionLock(task)

    expect(result).toBe('plain')
    expect(task).toHaveBeenCalledTimes(1)
  })
})
