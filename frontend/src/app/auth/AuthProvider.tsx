import { useEffect, useMemo, useState, type ReactNode } from 'react'
import {
  googleSignIn as apiGoogleSignIn,
  login as apiLogin,
  logout as apiLogout,
  verifyTwoFactorCode as apiVerifyTwoFactorCode,
} from '../../api/auth'
import { refreshTokens } from '../../api/client'
import { readUser, type CurrentUser } from '../../api/jwt'
import { getTokens, hasSession, onTokensChange } from '../../api/tokens'
import { AuthContext, type AuthState } from './AuthContext'

function currentUser(): CurrentUser | null {
  const tokens = getTokens()
  return tokens ? readUser(tokens.token) : null
}

// Knows who is logged in. It follows the access token, so the user changes on login,
// on logout, when a refresh fails (the client clears the token) and in other tabs.
// After a page load the token is gone from memory: the pages wait until a new one arrives, so that
// RequireAuth does not send a logged-in member to /login.
export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CurrentUser | null>(currentUser)
  const [restoring, setRestoring] = useState(() => !getTokens() && hasSession())

  useEffect(() => onTokensChange((tokens) => setUser(tokens ? readUser(tokens.token) : null)), [])

  // refreshTokens() clears the session (marker and token) only for 401 Auth.InvalidRefreshToken. On a network
  // error, 429 or 5xx it answers false and leaves the marker alone: the pages show up, and the next request
  // tries the refresh again.
  useEffect(() => {
    if (!restoring) return
    void refreshTokens()
      .catch(() => false)
      .finally(() => setRestoring(false))
  }, [restoring])

  const value = useMemo<AuthState>(
    () => ({
      user,
      login: apiLogin,
      googleSignIn: apiGoogleSignIn,
      verifyTwoFactorCode: apiVerifyTwoFactorCode,
      logout: apiLogout,
    }),
    [user]
  )

  return <AuthContext.Provider value={value}>{restoring ? null : children}</AuthContext.Provider>
}
