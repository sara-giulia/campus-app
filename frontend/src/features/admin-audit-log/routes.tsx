import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { AuditLogPageRoute } from './lazyPages'

export const adminAuditLogRoutes: RouteObject[] = [
  {
    path: 'admin/audit-log',
    element: (
      <RequireAuth role="Admin">
        <AuditLogPageRoute />
      </RequireAuth>
    ),
  },
]
