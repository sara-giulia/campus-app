import type { RouteObject } from 'react-router'
import { ForgotPasswordPage } from './ForgotPasswordPage'
import { LogoutPage } from './LogoutPage'
import { RegisterPage } from './RegisterPage'
import { ResetPasswordPage } from './ResetPasswordPage'

export const authRoutes: RouteObject[] = [
  { path: 'register', element: <RegisterPage /> },
  { path: 'forgot-password', element: <ForgotPasswordPage /> },
  { path: 'reset-password', element: <ResetPasswordPage /> },
  // Not behind RequireAuth: logout clears the user before it navigates home, and a guard would send the
  // member to /login first. Logging out needs no login (a visitor just ends on / too).
  { path: 'logout', element: <LogoutPage /> },
]
