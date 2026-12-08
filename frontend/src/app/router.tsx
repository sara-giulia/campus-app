import { createBrowserRouter, type RouteObject } from 'react-router'
import { authRoutes } from '../features/auth/routes'
import { favoritesRoutes } from '../features/favorites/routes'
import { listingsRoutes } from '../features/listings/routes'
import { messagesRoutes } from '../features/messages/routes'
import { moderationRoutes } from '../features/moderation/routes'
import { notificationsRoutes } from '../features/notifications/routes'
import { profileRoutes } from '../features/profile/routes'
import { reviewsRoutes } from '../features/reviews/routes'
import { memberSearchRoutes } from '../features/member-search/routes'
import { adminCategoriesRoutes } from '../features/admin-categories/routes'
import { adminMlRoutes } from '../features/admin-ml/routes'
import { adminMembersRoutes } from '../features/admin-members/routes'
import { adminPickupPointsRoutes } from '../features/admin-pickup-points/routes'
import { adminAuditLogRoutes } from '../features/admin-audit-log/routes'
import { adminDashboardRoutes } from '../features/admin-dashboard/routes'
import { Layout } from './Layout'
import { AdminLayout } from './admin/AdminLayout'
import { HomePage } from './pages/HomePage'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { ErrorPage } from './pages/ErrorPage'

// Every feature keeps its pages in frontend/src/features/<feature>/ and exports
// its routes from a routes.tsx file, for example:
//   export const reservationsRoutes: RouteObject[] = [
//     { path: 'reservations', element: <RequireAuth><MyReservationsPage /></RequireAuth> },
//   ]
// Then add it to featureRoutes below: one import and one line, nothing else changes.
const featureRoutes: RouteObject[] = [
  ...authRoutes,
  ...profileRoutes,
  ...listingsRoutes,
  ...messagesRoutes,
  ...favoritesRoutes,
  ...reviewsRoutes,
  ...notificationsRoutes,
  ...memberSearchRoutes,
]

// The admin pages share one frame (AdminLayout: grouped side navigation). Their paths stay /admin/...;
// a new admin page goes here and in app/admin/adminNav.ts.
const adminRoutes: RouteObject[] = [
  ...moderationRoutes,
  ...adminCategoriesRoutes,
  ...adminMlRoutes,
  ...adminMembersRoutes,
  ...adminPickupPointsRoutes,
  ...adminAuditLogRoutes,
  ...adminDashboardRoutes,
]

export const router = createBrowserRouter([
  {
    path: '/',
    element: <Layout />,
    errorElement: <ErrorPage />,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'login', element: <LoginPage /> },
      ...featureRoutes,
      { element: <AdminLayout />, children: adminRoutes },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
