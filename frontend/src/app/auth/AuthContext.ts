import { createContext, useContext } from 'react'
import type { LoginStartResult } from '../../api/auth'
import type { CurrentUser } from '../../api/jwt'

export interface AuthState {
  // null when nobody is logged in
  user: CurrentUser | null
  // Either logs the user in and stores the tokens, or returns a 2FA challenge id for the second step.
  login: (email: string, password: string) => Promise<LoginStartResult>
  // Same as login, but exchanges a Google ID token (from Google Identity Services) for a session.
  googleSignIn: (idToken: string) => Promise<LoginStartResult>
  // Finishes a 2FA sign-in with the 6-digit code sent to the member's email.
  verifyTwoFactorCode: (challengeId: string, code: string) => Promise<void>
  logout: () => Promise<void>
}

export const AuthContext = createContext<AuthState | null>(null)

// The logged-in user and login/logout, from any page: const { user, logout } = useAuth()
export function useAuth(): AuthState {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used inside <AuthProvider>.')
  return context
}
