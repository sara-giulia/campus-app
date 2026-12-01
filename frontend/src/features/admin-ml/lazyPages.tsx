import { lazy } from 'react'
import { LazyPage } from '../../app/LazyPage'

const MetricsPageLazy = lazy(() => import('./MetricsPage').then((m) => ({ default: m.MetricsPage })))
const ModelVersionsPageLazy = lazy(() => import('./ModelVersionsPage').then((m) => ({ default: m.ModelVersionsPage })))
const PriceAccuracyPageLazy = lazy(() => import('./PriceAccuracyPage').then((m) => ({ default: m.PriceAccuracyPage })))

export function MetricsPageRoute() {
  return (
    <LazyPage>
      <MetricsPageLazy />
    </LazyPage>
  )
}

export function PriceAccuracyPageRoute() {
  return (
    <LazyPage>
      <PriceAccuracyPageLazy />
    </LazyPage>
  )
}

export function ModelVersionsPageRoute() {
  return (
    <LazyPage>
      <ModelVersionsPageLazy />
    </LazyPage>
  )
}
