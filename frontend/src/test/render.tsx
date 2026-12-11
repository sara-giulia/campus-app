// Renders a page or component the way the app does (main.tsx): language, auth and a router,
// so a test only says where the user is and who is logged in.
import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactElement } from 'react'
import { createMemoryRouter, RouterProvider, type RouteObject } from 'react-router'
import { vi } from 'vitest'
import type { CurrentUser } from '../api/jwt'
import { AuthContext, type AuthState } from '../app/auth/AuthContext'
import { LanguageProvider } from '../i18n/LanguageProvider'
import type { TKey } from '../i18n/ro'
import { applyLanguage, translate, type Language, type Params } from '../i18n/store'

export const STUDENT: CurrentUser = { id: '11111111-1111-1111-1111-111111111111', email: 'student@campus.test', role: 'Student' }
export const ADMIN: CurrentUser = { id: '22222222-2222-2222-2222-222222222222', email: 'admin@campus.test', role: 'Admin' }

export interface RenderPageOptions {
  // The URL the user opens, query string included. Default '/'.
  route?: string
  // The route pattern of the page, for useParams ('/listings/:id'). Default: the path of route.
  path?: string
  // More pages the test needs to land on, e.g. { path: '/login', element: <LoginPage /> }.
  // Any other URL renders nothing; read where the user went from router.state.location.
  routes?: RouteObject[]
  // The logged-in member, or null (default) for a visitor.
  member?: CurrentUser | null
  // Default 'ro', the language of the app.
  language?: Language
  // Fake timers that still move with real time, so findBy* keeps working; user-event follows them.
  fakeTimers?: boolean
}

export function renderPage(ui: ReactElement, options: RenderPageOptions = {}) {
  const { route = '/', member = null, language = 'ro', fakeTimers = false } = options
  if (fakeTimers) vi.useFakeTimers({ shouldAdvanceTime: true })
  applyLanguage(language)

  const auth = {
    user: member,
    login: vi.fn<AuthState['login']>(),
    googleSignIn: vi.fn<AuthState['googleSignIn']>(),
    verifyTwoFactorCode: vi.fn<AuthState['verifyTwoFactorCode']>(),
    logout: vi.fn<AuthState['logout']>(),
  }
  const router = createMemoryRouter(
    [{ path: options.path ?? route.split('?')[0], element: ui }, ...(options.routes ?? []), { path: '*', element: null }],
    { initialEntries: [route] },
  )
  const user = userEvent.setup(
    fakeTimers
      ? {
          advanceTimers: async (ms: number) => {
            await vi.advanceTimersByTimeAsync(ms)
          },
        }
      : {},
  )

  const result = render(
    <LanguageProvider>
      <AuthContext.Provider value={auth}>
        <RouterProvider router={router} />
      </AuthContext.Provider>
    </LanguageProvider>,
  )
  return { ...result, user, router, auth }
}

// The text the app shows for a key, in the language of the test (Romanian unless the test chose
// another one), with its {placeholders} filled: t('common.requestFailed', { status: 500 }).
export function t(key: TKey, params?: Params): string {
  return translate(key, params)
}
