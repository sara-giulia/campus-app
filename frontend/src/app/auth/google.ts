// Loads the Google Identity Services client script and exposes a narrow, typed view of
// the few globals the sign-in button needs. GIS attaches everything to window.google.
// Only the pieces we call are declared; the full surface is large and would just add
// noise. The loader returns the same promise on repeat calls, so mounting the button on
// both LoginPage and RegisterPage still fetches the script once per session.

const GIS_SCRIPT_URL = 'https://accounts.google.com/gsi/client'

export interface GoogleCredentialResponse {
  credential: string
}

export interface GoogleButtonOptions {
  theme: 'outline' | 'filled_blue' | 'filled_black'
  size: 'small' | 'medium' | 'large'
  text: 'signin_with' | 'signup_with' | 'continue_with'
  shape: 'rectangular' | 'pill'
  logo_alignment: 'left' | 'center'
  width?: number
  locale?: string
}

export interface GoogleIdApi {
  initialize: (config: {
    client_id: string
    callback: (response: GoogleCredentialResponse) => void
    auto_select?: boolean
    cancel_on_tap_outside?: boolean
  }) => void
  renderButton: (parent: HTMLElement, options: GoogleButtonOptions) => void
  cancel: () => void
}

interface GoogleGlobal {
  accounts?: { id?: GoogleIdApi }
}

interface GoogleWindow extends Window {
  google?: GoogleGlobal
}

let loader: Promise<GoogleIdApi> | null = null

// Resolves with the GIS id API once the script finished loading (same promise on repeat
// calls). Rejects when the script tag errors out — the caller renders a fallback then.
export function loadGoogleIdentity(): Promise<GoogleIdApi> {
  if (loader) return loader
  loader = new Promise<GoogleIdApi>((resolve, reject) => {
    const existing = document.querySelector<HTMLScriptElement>(`script[src="${GIS_SCRIPT_URL}"]`)
    if (existing) {
      attach(existing, resolve, reject)
      return
    }
    const script = document.createElement('script')
    script.src = GIS_SCRIPT_URL
    script.async = true
    script.defer = true
    attach(script, resolve, reject)
    document.head.appendChild(script)
  })
  // On failure, let the next caller retry instead of caching the rejection forever.
  loader.catch(() => {
    loader = null
  })
  return loader
}

function attach(
  script: HTMLScriptElement,
  resolve: (api: GoogleIdApi) => void,
  reject: (reason: Error) => void
) {
  script.addEventListener('load', () => {
    const api = (window as GoogleWindow).google?.accounts?.id
    if (api) resolve(api)
    else reject(new Error('Google Identity Services loaded without the expected id API.'))
  })
  script.addEventListener('error', () => reject(new Error('Failed to load Google Identity Services.')))
}

// Decodes the "email" claim from a Google ID token for the UI only (showing which address
// the 2FA code was sent to). The API still verifies the token on the server, so a tampered
// value here only changes what the 2FA screen says, never who signs in.
export function readEmailFromIdToken(idToken: string): string | null {
  const payload = idToken.split('.')[1]
  if (!payload) return null
  try {
    const base64 = payload.replace(/-/g, '+').replace(/_/g, '/')
    const json = new TextDecoder().decode(Uint8Array.from(atob(base64), (c) => c.charCodeAt(0)))
    const claims = JSON.parse(json) as { email?: string }
    return typeof claims.email === 'string' ? claims.email : null
  } catch {
    return null
  }
}
