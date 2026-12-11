// The access token from POST /auth/login and POST /auth/refresh lives in memory only. The refresh token
// is never seen here: the API keeps it in an HttpOnly cookie that scripts cannot read. This module tells
// the rest of the app (AuthProvider) every time the access token changes.
//
// localStorage holds only a marker that says "this browser has a session" (not a secret). With it, a page
// load knows whether to ask the API for a new access token, and the other tabs learn about login and logout.

export interface Tokens {
  token: string
  expiresAt: string
}

export const SESSION_KEY = 'campusmarket.session'

// Where older versions kept both tokens. Removed on startup: those users log in once more.
const LEGACY_KEY = 'campusmarket.tokens'
localStorage.removeItem(LEGACY_KEY)

type Listener = (tokens: Tokens | null) => void
const listeners = new Set<Listener>()
const otherTabLoginListeners = new Set<() => void>()
let current: Tokens | null = null

export function getTokens(): Tokens | null {
  return current
}

// True when logged in, also before the first access token of this page was fetched.
export function hasSession(): boolean {
  return localStorage.getItem(SESSION_KEY) !== null
}

function publish(tokens: Tokens | null): void {
  // Only these two fields are kept, whatever else the answer carried.
  current = tokens && { token: tokens.token, expiresAt: tokens.expiresAt }
  listeners.forEach((listener) => listener(current))
}

// A new login. The marker gets a new value, so the other tabs notice even if another member was logged in.
export function startSession(tokens: Tokens): void {
  localStorage.setItem(SESSION_KEY, `${Date.now()}-${Math.random()}`)
  publish(tokens)
}

// A refreshed access token of the same session, or null to log out.
export function setTokens(tokens: Tokens | null): void {
  if (!tokens) localStorage.removeItem(SESSION_KEY)
  else if (!hasSession()) localStorage.setItem(SESSION_KEY, `${Date.now()}-${Math.random()}`)
  publish(tokens)
}

export function onTokensChange(listener: Listener): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export function onLoginInAnotherTab(listener: () => void): () => void {
  otherTabLoginListeners.add(listener)
  return () => otherTabLoginListeners.delete(listener)
}

// Login or logout in another tab of the same browser (key null: the whole storage was cleared).
window.addEventListener('storage', (event) => {
  if (event.key !== SESSION_KEY && event.key !== null) return
  if (!hasSession()) publish(null)
  else if (event.key === SESSION_KEY) {
    // The token in memory may belong to the previous member: drop it and ask for a new one.
    current = null
    otherTabLoginListeners.forEach((listener) => listener())
  }
})
