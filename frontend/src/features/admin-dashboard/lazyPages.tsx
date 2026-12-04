import { lazyWithReload } from '../../app/lazyWithReload'
import { LazyPage } from '../../app/LazyPage'

const AdminDashboardPageLazy = lazyWithReload(() =>
  import('./AdminDashboardPage').then((m) => ({ default: m.AdminDashboardPage })),
)

export function AdminDashboardPageRoute() {
  return (
    <LazyPage>
      <AdminDashboardPageLazy />
    </LazyPage>
  )
}
