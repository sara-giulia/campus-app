import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { MetricsPageRoute, PriceAccuracyPageRoute } from './lazyPages'

export const adminMlRoutes: RouteObject[] = [
  { path: 'admin/price-accuracy', element: <RequireAuth role="Admin"><PriceAccuracyPageRoute /></RequireAuth> },
  { path: 'admin/metrics', element: <RequireAuth role="Admin"><MetricsPageRoute /></RequireAuth> },
]
