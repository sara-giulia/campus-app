// Test data through the API (Arrange), so the page is only used for what a test is about.
// Every call to /auth/login here takes one permit of the API's "login" rate limit (5 per minute per IP):
// count it in the budget at the top of e2e/login.spec.ts.

import { readFile } from 'node:fs/promises'
import { API_URL, STUDENT_STORAGE_STATE } from './env.ts'

export interface Tokens {
  token: string
  expiresAt: string
  refreshToken: string
}

export interface NewListing {
  title: string
  category: 'Textbook' | 'Notes' | 'Electronics' | 'LabEquipment' | 'Other'
  condition: 'New' | 'Good' | 'Worn'
  price: number
}

// Key of the tokens in localStorage (src/api/tokens.ts).
export const TOKENS_STORAGE_KEY = 'campusmarket.tokens'

async function call<T>(method: string, path: string, body?: unknown, token?: string): Promise<T> {
  const headers: Record<string, string> = { 'Content-Type': 'application/json' }
  if (token) headers.Authorization = `Bearer ${token}`
  const response = await fetch(`${API_URL}/api/v1${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (!response.ok) throw new Error(`${method} ${path} answered ${response.status}: ${await response.text()}`)
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

// POST /auth/register: 201, no tokens. Uses the "register" limit (raised to 50 locally and in CI).
export async function registerMember(name: string, email: string, password: string): Promise<void> {
  await call('POST', '/auth/register', { name, email, password, confirmPassword: password })
}

// POST /auth/login for a member without 2FA. Takes one "login" permit.
export async function loginThroughApi(email: string, password: string): Promise<Tokens> {
  return call<Tokens>('POST', '/auth/login', { email, password })
}

// The access token of the Student saved by the setup project (no new login, no permit).
export async function studentAccessToken(): Promise<string> {
  const state = JSON.parse(await readFile(STUDENT_STORAGE_STATE, 'utf8')) as {
    origins: { localStorage: { name: string; value: string }[] }[]
  }
  const entry = state.origins.flatMap((origin) => origin.localStorage).find((item) => item.name === TOKENS_STORAGE_KEY)
  if (!entry) throw new Error(`${STUDENT_STORAGE_STATE} has no ${TOKENS_STORAGE_KEY}; did the setup project run?`)
  return (JSON.parse(entry.value) as Tokens).token
}

// POST /listings (a draft), then POST /listings/{id}/publish. Returns the id of the published listing.
export async function createPublishedListing(token: string, listing: NewListing): Promise<string> {
  const { id } = await call<{ id: string }>(
    'POST',
    '/listings',
    { ...listing, description: null, pickupPointId: null, customPickup: null },
    token,
  )
  await call('POST', `/listings/${id}/publish`, undefined, token)
  return id
}
