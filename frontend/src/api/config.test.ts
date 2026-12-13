import { describe, expect, it, vi } from 'vitest'

describe('config', () => {
  it('given VITE_API_URL has trailing slashes when loaded then they are trimmed', async () => {
    vi.resetModules()
    vi.stubEnv('VITE_API_URL', 'https://api.example.com///')
    vi.stubEnv('VITE_GOOGLE_CLIENT_ID', '  google-id  \n')

    const config = await import('./config')

    expect(config.API_URL).toBe('https://api.example.com')
    expect(config.GOOGLE_CLIENT_ID).toBe('google-id')
    expect(config.API_PREFIX).toBe('/api/v1')
  })

  it('given no env values when loaded then defaults to empty strings', async () => {
    vi.resetModules()
    vi.stubEnv('VITE_API_URL', '')
    vi.stubEnv('VITE_GOOGLE_CLIENT_ID', '')

    const config = await import('./config')

    expect(config.API_URL).toBe('')
    expect(config.GOOGLE_CLIENT_ID).toBe('')
  })

  it('given a url without trailing slashes when loaded then it is unchanged', async () => {
    vi.resetModules()
    vi.stubEnv('VITE_API_URL', 'https://api.example.com')

    const config = await import('./config')

    expect(config.API_URL).toBe('https://api.example.com')
  })

  it('given the env variables are absent when loaded then the nullish fallback is used', async () => {
    vi.resetModules()
    // Mock import.meta.env so both lookups are undefined; the ?? '' branches run.
    vi.doMock('./config', async () => {
      const original = await vi.importActual<typeof import('./config')>('./config')
      return original
    })
    // Override the globalThis env to force undefined.
    const original = { ...import.meta.env }
    delete (import.meta.env as Record<string, unknown>).VITE_API_URL
    delete (import.meta.env as Record<string, unknown>).VITE_GOOGLE_CLIENT_ID
    try {
      const config = await import('./config')

      expect(config.API_URL).toBe('')
      expect(config.GOOGLE_CLIENT_ID).toBe('')
    } finally {
      Object.assign(import.meta.env, original)
    }
  })
})
