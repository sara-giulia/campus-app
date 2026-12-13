// Test data through the API (Arrange), so the page is only used for what a test is about.
// Every call to /auth/login or /auth/login/verify-code here takes one permit of the API's "login" rate limit
// (RateLimiting__LoginPermitLimit, 50 per minute per IP in e2e, 5 in production): count it in the budget at the
// top of e2e/login.spec.ts.

import { readFile } from 'node:fs/promises'
import { ADMIN_EMAIL, ADMIN_PASSWORD } from './admin.ts'
import { API_URL, STUDENT_FILE } from './env.ts'
import { deleteMessagesTo, getLatestTwoFactorCode } from './mailpit.ts'

export interface Tokens {
  token: string
  expiresAt: string
  // Value of the HttpOnly cookie campusmarket_refresh, for a browser context. Works for one context only:
  // the first refresh replaces it.
  refreshCookie: string
}

export interface Student {
  email: string
  token: string
}

export interface NewListing {
  title: string
  category: 'Textbook' | 'Notes' | 'Electronics' | 'LabEquipment' | 'Other'
  condition: 'New' | 'Good' | 'Worn'
  price: number
}

// Name of the cookie with the refresh token (Common/Auth/RefreshTokenCookie.cs).
export const REFRESH_COOKIE = 'campusmarket_refresh'

async function send(method: string, path: string, body?: unknown, token?: string): Promise<Response> {
  const headers: Record<string, string> = { 'Content-Type': 'application/json' }
  if (token) headers.Authorization = `Bearer ${token}`
  const response = await fetch(`${API_URL}/api/v1${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (!response.ok) throw new Error(`${method} ${path} answered ${response.status}: ${await response.text()}`)
  return response
}

async function call<T>(method: string, path: string, body?: unknown, token?: string): Promise<T> {
  const response = await send(method, path, body, token)
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

// POST /auth/register: 201, no tokens. Uses the "register" limit (raised to 50 locally and in CI).
export async function registerMember(name: string, email: string, password: string): Promise<void> {
  await call('POST', '/auth/register', { name, email, password, confirmPassword: password })
}

// A sign-in answer: the access token in the body, the refresh token in the cookie.
async function signIn(path: string, body: unknown): Promise<Tokens> {
  const response = await send('POST', path, body)
  const prefix = `${REFRESH_COOKIE}=`
  const cookie = response.headers.getSetCookie().find((value) => value.startsWith(prefix))
  if (!cookie) throw new Error(`POST ${path} set no ${REFRESH_COOKIE} cookie.`)
  const { token, expiresAt } = (await response.json()) as { token: string; expiresAt: string }
  return { token, expiresAt, refreshCookie: cookie.slice(prefix.length).split(';')[0] ?? '' }
}

// POST /auth/login for a member without 2FA. Takes one "login" permit.
export async function loginThroughApi(email: string, password: string): Promise<Tokens> {
  return signIn('/auth/login', { email, password })
}

// The Student saved by the setup project.
export async function readStudent(): Promise<Student> {
  return JSON.parse(await readFile(STUDENT_FILE, 'utf8')) as Student
}

// Its access token (no new login, no permit).
export async function studentAccessToken(): Promise<string> {
  return (await readStudent()).token
}

// POST /listings. Returns the id of the new draft.
export async function createDraftListing(token: string, listing: NewListing): Promise<string> {
  const { id } = await call<{ id: string }>(
    'POST',
    '/listings',
    { ...listing, description: null, pickupPointId: null, customPickup: null },
    token,
  )
  return id
}

// A draft, then POST /listings/{id}/publish. Returns the id of the published listing.
export async function createPublishedListing(token: string, listing: NewListing): Promise<string> {
  const id = await createDraftListing(token, listing)
  await call('POST', `/listings/${id}/publish`, undefined, token)
  return id
}

export interface MyProfile {
  id: string
  name: string
  email: string
}

export interface MyReservation {
  reservationId: string
  listingId: string
  listingTitle: string
  status: 'Active' | 'Completed' | 'Expired' | 'Cancelled'
}

interface LoginChallenge {
  requiresTwoFactor: boolean
  challengeId: string | null
}

// GET /members/me: the id of the member the token belongs to.
export async function getMyProfile(token: string): Promise<MyProfile> {
  return call<MyProfile>('GET', '/members/me', undefined, token)
}

// POST /listings/{id}/reservations: the buyer reserves the listing at its price.
export async function reserveListing(token: string, listingId: string): Promise<void> {
  await call('POST', `/listings/${listingId}/reservations`, undefined, token)
}

// GET /members/me/reservations: the reservations the member made (buyer side), with their ids.
export async function getMyReservations(token: string): Promise<MyReservation[]> {
  const { items } = await call<{ items: MyReservation[] }>('GET', '/members/me/reservations', undefined, token)
  return items
}

// The reservation the buyer made on one listing (its id is only in the buyer's GET /members/me/reservations).
export async function getReservationId(buyerToken: string, listingId: string): Promise<string> {
  const reservation = (await getMyReservations(buyerToken)).find((item) => item.listingId === listingId)
  if (!reservation) throw new Error(`The buyer has no reservation on listing ${listingId}.`)
  return reservation.reservationId
}

// POST /listings/{id}/reservations/{reservationId}/confirm with the seller's token (no page exists for it).
export async function confirmSale(token: string, listingId: string, reservationId: string): Promise<void> {
  await call('POST', `/listings/${listingId}/reservations/${reservationId}/confirm`, undefined, token)
}

// POST /listings/{id}/conversations: the first message to the seller. Returns the conversation id.
export async function startConversation(token: string, listingId: string, text: string): Promise<string> {
  const { conversationId } = await call<{ conversationId: string }>(
    'POST',
    `/listings/${listingId}/conversations`,
    { text },
    token,
  )
  return conversationId
}

// POST /listings/{id}/reports: reports someone else's listing.
export async function reportListing(token: string, listingId: string, reason: string): Promise<void> {
  await call('POST', `/listings/${listingId}/reports`, { reason }, token)
}

// The seeded Admin's tokens through the API: POST /auth/login (a challenge, the Admin always has 2FA), the code
// from Mailpit, then POST /auth/login/verify-code. Takes two "login" permits. The code is never logged.
export async function loginAdminThroughApi(): Promise<Tokens> {
  await deleteMessagesTo(ADMIN_EMAIL)
  const { requiresTwoFactor, challengeId } = await call<LoginChallenge>('POST', '/auth/login', {
    email: ADMIN_EMAIL,
    password: ADMIN_PASSWORD,
  })
  if (!requiresTwoFactor || !challengeId) throw new Error('The Admin login did not ask for a 2FA code.')
  const code = await getLatestTwoFactorCode(ADMIN_EMAIL)
  return signIn('/auth/login/verify-code', { challengeId, code })
}
