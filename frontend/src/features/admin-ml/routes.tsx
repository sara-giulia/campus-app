import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { MetricsPage } from './MetricsPage'
import { PriceAccuracyPage } from './PriceAccuracyPage'

export const adminMlRoutes: RouteObject[] = [
  { path: 'admin/price-accuracy', element: <RequireAuth role="Admin"><PriceAccuracyPage /></RequireAuth> },
  { path: 'admin/metrics', element: <RequireAuth role="Admin"><MetricsPage /></RequireAuth> },
]
