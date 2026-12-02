import { lazy } from 'react'
import { LazyPage } from '../../app/LazyPage'

const AdminDashboardPageLazy = lazy(() =>
  import('./AdminDashboardPage').then((m) => ({ default: m.AdminDashboardPage })),
)

export function AdminDashboardPageRoute() {
  return (
    <LazyPage>
      <AdminDashboardPageLazy />
    </LazyPage>
  )
}
