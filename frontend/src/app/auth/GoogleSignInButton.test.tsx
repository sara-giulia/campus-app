import { screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { GoogleAlternative, GoogleSignInButton } from './GoogleSignInButton'
import * as googleModule from './google'
import * as configModule from '../../api/config'

type GoogleIdApi = googleModule.GoogleIdApi

function fakeApi(): GoogleIdApi {
  return {
    initialize: vi.fn(),
    renderButton: vi.fn(),
    cancel: vi.fn(),
  }
}

describe('GoogleSignInButton', () => {
  beforeEach(() => {
    vi.spyOn(configModule, 'GOOGLE_CLIENT_ID', 'get').mockReturnValue('client-id-123')
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('given no client id when rendered then shows nothing', () => {
    vi.spyOn(configModule, 'GOOGLE_CLIENT_ID', 'get').mockReturnValue('')

    const { container } = renderPage(<GoogleSignInButton mode="signin" onCredential={vi.fn()} />)

    expect(container.firstChild).toBeNull()
  })

  it('given a client id when the script loads then initializes and renders the official button', async () => {
    const api = fakeApi()
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockResolvedValue(api)
    const onCredential = vi.fn()

    renderPage(<GoogleSignInButton mode="signin" onCredential={onCredential} />)

    await waitFor(() => {
      expect(api.initialize).toHaveBeenCalled()
      expect(api.renderButton).toHaveBeenCalled()
    })
    expect(vi.mocked(api.initialize).mock.calls[0]![0].client_id).toBe('client-id-123')
  })

  it('given the script fails to load when rendered then shows the load failed alert', async () => {
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockRejectedValue(new Error('boom'))

    renderPage(<GoogleSignInButton mode="signin" onCredential={vi.fn()} />)

    expect(await screen.findByText(t('login.google.error.loadFailed'))).toBeVisible()
  })

  it('given initialize throws when rendered then shows the load failed alert', async () => {
    const api = fakeApi()
    vi.mocked(api.initialize).mockImplementation(() => {
      throw new Error('bad origin')
    })
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockResolvedValue(api)

    renderPage(<GoogleSignInButton mode="signin" onCredential={vi.fn()} />)

    expect(await screen.findByText(t('login.google.error.loadFailed'))).toBeVisible()
  })

  it('given disabled when rendered then forwards the aria-busy and data-disabled attributes', async () => {
    const api = fakeApi()
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockResolvedValue(api)

    const { container } = renderPage(<GoogleSignInButton mode="signin" disabled onCredential={vi.fn()} />)

    const host = container.querySelector('.google-signin') as HTMLElement
    expect(host).not.toBeNull()
    expect(host.getAttribute('aria-busy')).toBe('true')
    expect(host.getAttribute('data-disabled')).toBe('true')
  })

  it('given the script fails to load after the component unmounts then setFailed is never called', async () => {
    let reject: (err: Error) => void = () => {}
    const loadPromise = new Promise<googleModule.GoogleIdApi>((_, r) => {
      reject = r
    })
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockReturnValue(loadPromise)

    const { unmount } = renderPage(<GoogleSignInButton mode="signin" onCredential={vi.fn()} />)
    unmount()
    reject(new Error('load failed'))
    await loadPromise.catch(() => undefined)

    // The alert never shows because the cancelled flag is set before the rejection resolves.
    expect(screen.queryByText(t('login.google.error.loadFailed'))).not.toBeInTheDocument()
  })

  it('given the component unmounts before the script loads then skips initialize and cancels', async () => {
    const api = fakeApi()
    let resolve: (api: GoogleIdApi) => void = () => {}
    const loadPromise = new Promise<GoogleIdApi>((r) => {
      resolve = r
    })
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockReturnValue(loadPromise)

    const { unmount } = renderPage(<GoogleSignInButton mode="signin" onCredential={vi.fn()} />)
    unmount()
    resolve(api)
    await loadPromise

    expect(api.initialize).not.toHaveBeenCalled()
    expect(api.renderButton).not.toHaveBeenCalled()
  })

  it('given Google answers with a credential when initialize fires the callback then calls onCredential with the email claim', async () => {
    const api = fakeApi()
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockResolvedValue(api)
    vi.spyOn(googleModule, 'readEmailFromIdToken').mockReturnValue('ana@example.com')
    const onCredential = vi.fn()

    renderPage(<GoogleSignInButton mode="signup" onCredential={onCredential} />)

    await waitFor(() => expect(api.initialize).toHaveBeenCalled())
    const config = vi.mocked(api.initialize).mock.calls[0]![0]
    config.callback({ credential: 'id.token.value' })
    expect(onCredential).toHaveBeenCalledWith({ idToken: 'id.token.value', email: 'ana@example.com' })
  })
})

describe('GoogleAlternative', () => {
  beforeEach(() => {
    vi.spyOn(configModule, 'GOOGLE_CLIENT_ID', 'get').mockReturnValue('client-id-123')
    vi.spyOn(googleModule, 'loadGoogleIdentity').mockResolvedValue(fakeApi())
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('given no client id when rendered then shows nothing', () => {
    vi.spyOn(configModule, 'GOOGLE_CLIENT_ID', 'get').mockReturnValue('')

    const { container } = renderPage(<GoogleAlternative mode="signin" onCredential={vi.fn()} />)

    expect(container.firstChild).toBeNull()
  })

  it('given a client id when rendered then shows the "or" separator', () => {
    renderPage(<GoogleAlternative mode="signin" onCredential={vi.fn()} />)

    expect(screen.getByText(t('login.google.or'))).toBeVisible()
  })
})
