import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { AdminPickupPointsPage } from './AdminPickupPointsPage'

export const adminPickupPointsRoutes: RouteObject[] = [
  {
    path: 'admin/pickup-points',
    element: (
      <RequireAuth role="Admin">
        <AdminPickupPointsPage />
      </RequireAuth>
    ),
  },
]
