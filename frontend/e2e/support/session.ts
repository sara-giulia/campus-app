// A second member in a test (buyer, reporter, seller of someone else's listing, Admin), next to the shared Student
// of the setup project. newMember takes one "login" permit; count it in the budget at the top of e2e/login.spec.ts.

import type { Browser, BrowserContextOptions, Page } from '@playwright/test'
import { ro, type TKey } from '../../src/i18n/ro/index.ts'
import { getMyProfile, loginThroughApi, REFRESH_COOKIE, registerMember, type Tokens } from './api.ts'
import { BASE_URL } from './env.ts'
import { TEST_PASSWORD, uniqueEmail, uniqueName } from './testData.ts'

export interface Member {
  id: string
  email: string
  name: string
  tokens: Tokens
}

// Registers a new Student (2FA off) and logs it in through the API (1 "login" permit).
export async function newMember(prefix = 'member'): Promise<Member> {
  const email = uniqueEmail(prefix)
  const name = uniqueName(`E2E ${prefix}`)
  await registerMember(name, email, TEST_PASSWORD)
  const tokens = await loginThroughApi(email, TEST_PASSWORD)
  const { id } = await getMyProfile(tokens.token)
  return { id, email, name, tokens }
}

// Marker in localStorage that makes the page ask for an access token on load (SESSION_KEY, src/api/tokens.ts).
const SESSION_KEY = 'campusmarket.session'

// What a browser holds after a login: the HttpOnly refresh cookie and the marker. Use it for one context only.
export function sessionState(tokens: Tokens): Exclude<BrowserContextOptions['storageState'], string | undefined> {
  return {
    cookies: [
      {
        name: REFRESH_COOKIE,
        value: tokens.refreshCookie,
        domain: new URL(BASE_URL).hostname,
        path: '/api/v1/auth',
        expires: Math.floor(Date.now() / 1000) + 7 * 24 * 60 * 60,
        httpOnly: true,
        secure: false,
        sameSite: 'Strict',
      },
    ],
    origins: [{ origin: BASE_URL, localStorage: [{ name: SESSION_KEY, value: 'e2e' }] }],
  }
}

// A page of a new browser context, logged in with `tokens` (no visit to /login).
// The context holds a live stream (/members/me/events): close it at the end, `await page.context().close()`.
export async function openAs(browser: Browser, tokens: Tokens): Promise<Page> {
  const context = await browser.newContext({ storageState: sessionState(tokens) })
  return context.newPage()
}

const escapeRegExp = (value: string) => value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')

// A text of ro.ts that has {placeholders}, as a whole-text RegExp: the fixed parts come from ro.ts, each placeholder
// given in `params` must be that value, every other placeholder matches anything (a date, a formatted price).
// text('reviews.seller.ratingOf5', { rating: 5 }) → /^5 din 5$/
export function text(key: TKey, params: Record<string, string | number> = {}): RegExp {
  const pattern = ro[key]
    .split(/(\{\w+\})/)
    .map((part) => {
      const name = /^\{(\w+)\}$/.exec(part)?.[1]
      if (name === undefined) return escapeRegExp(part)
      return name in params ? escapeRegExp(String(params[name])) : '.+'
    })
    .join('')
  return new RegExp(`^${pattern}$`)
}
