import { describe, expect, it } from 'vitest'
import { adminAuditLogRoutes } from './admin-audit-log/routes'
import { adminCategoriesRoutes } from './admin-categories/routes'
import { adminDashboardRoutes } from './admin-dashboard/routes'
import { adminMembersRoutes } from './admin-members/routes'
import { adminMlRoutes } from './admin-ml/routes'
import { adminPickupPointsRoutes } from './admin-pickup-points/routes'
import { authRoutes } from './auth/routes'
import { favoritesRoutes } from './favorites/routes'
import { listingsRoutes } from './listings/routes'
import { memberSearchRoutes } from './member-search/routes'
import { messagesRoutes } from './messages/routes'
import { moderationRoutes } from './moderation/routes'
import { notificationsRoutes } from './notifications/routes'
import { profileRoutes } from './profile/routes'
import { reviewsRoutes } from './reviews/routes'

// Keeps every feature's route list imported, so each routes.tsx module runs once.
// The shape of a RouteObject is the React Router concern; we only check the paths line up.
describe('feature routes', () => {
  it.each([
    ['adminAuditLogRoutes', adminAuditLogRoutes],
    ['adminCategoriesRoutes', adminCategoriesRoutes],
    ['adminDashboardRoutes', adminDashboardRoutes],
    ['adminMembersRoutes', adminMembersRoutes],
    ['adminMlRoutes', adminMlRoutes],
    ['adminPickupPointsRoutes', adminPickupPointsRoutes],
    ['authRoutes', authRoutes],
    ['favoritesRoutes', favoritesRoutes],
    ['listingsRoutes', listingsRoutes],
    ['memberSearchRoutes', memberSearchRoutes],
    ['messagesRoutes', messagesRoutes],
    ['moderationRoutes', moderationRoutes],
    ['notificationsRoutes', notificationsRoutes],
    ['profileRoutes', profileRoutes],
    ['reviewsRoutes', reviewsRoutes],
  ])('given %s when read then is a non-empty array of route objects', (_, routes) => {
    expect(Array.isArray(routes)).toBe(true)
    expect(routes.length).toBeGreaterThan(0)
    for (const route of routes) {
      expect(typeof route.path).toBe('string')
    }
  })
})
