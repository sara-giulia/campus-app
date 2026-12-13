import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { AdminDashboardPageRoute } from './lazyPages'

export const adminDashboardRoutes: RouteObject[] = [
  {
    path: 'admin',
    element: (
      <RequireAuth role="Admin">
        <AdminDashboardPageRoute />
      </RequireAuth>
    ),
  },
]
