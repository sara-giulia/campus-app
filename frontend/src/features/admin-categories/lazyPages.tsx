import { lazy } from 'react'
import { LazyPage } from '../../app/LazyPage'

const AdminCategoriesPageLazy = lazy(() => import('./AdminCategoriesPage').then((m) => ({ default: m.AdminCategoriesPage })))

export function AdminCategoriesPageRoute() {
  return (
    <LazyPage>
      <AdminCategoriesPageLazy />
    </LazyPage>
  )
}
