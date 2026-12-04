import { lazyWithReload } from '../../app/lazyWithReload'
import { LazyPage } from '../../app/LazyPage'

const MetricsPageLazy = lazyWithReload(() => import('./MetricsPage').then((m) => ({ default: m.MetricsPage })))
const ModelVersionsPageLazy = lazyWithReload(() => import('./ModelVersionsPage').then((m) => ({ default: m.ModelVersionsPage })))
const PriceAccuracyPageLazy = lazyWithReload(() => import('./PriceAccuracyPage').then((m) => ({ default: m.PriceAccuracyPage })))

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
