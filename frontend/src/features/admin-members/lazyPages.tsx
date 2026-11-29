import { lazy } from 'react'
import { LazyPage } from '../../app/LazyPage'

const AdminMembersPageLazy = lazy(() => import('./AdminMembersPage').then((m) => ({ default: m.AdminMembersPage })))

export function AdminMembersPageRoute() {
  return (
    <LazyPage>
      <AdminMembersPageLazy />
    </LazyPage>
  )
}
