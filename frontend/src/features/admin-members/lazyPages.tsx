import { lazyWithReload } from '../../app/lazyWithReload'
import { LazyPage } from '../../app/LazyPage'

const AdminMembersPageLazy = lazyWithReload(() => import('./AdminMembersPage').then((m) => ({ default: m.AdminMembersPage })))

export function AdminMembersPageRoute() {
  return (
    <LazyPage>
      <AdminMembersPageLazy />
    </LazyPage>
  )
}
