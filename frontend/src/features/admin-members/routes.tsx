import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { AdminMembersPageRoute } from './lazyPages'

export const adminMembersRoutes: RouteObject[] = [
  {
    path: 'admin/members',
    element: (
      <RequireAuth role="Admin">
        <AdminMembersPageRoute />
      </RequireAuth>
    ),
  },
]
