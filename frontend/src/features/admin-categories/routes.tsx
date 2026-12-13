import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { AdminCategoriesPageRoute } from './lazyPages'

export const adminCategoriesRoutes: RouteObject[] = [
  {
    path: 'admin/categories',
    element: (
      <RequireAuth role="Admin">
        <AdminCategoriesPageRoute />
      </RequireAuth>
    ),
  },
]
