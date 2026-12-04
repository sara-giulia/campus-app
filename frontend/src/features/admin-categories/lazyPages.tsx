import { lazyWithReload } from '../../app/lazyWithReload'
import { LazyPage } from '../../app/LazyPage'

const AdminCategoriesPageLazy = lazyWithReload(() => import('./AdminCategoriesPage').then((m) => ({ default: m.AdminCategoriesPage })))

export function AdminCategoriesPageRoute() {
  return (
    <LazyPage>
      <AdminCategoriesPageLazy />
    </LazyPage>
  )
}
