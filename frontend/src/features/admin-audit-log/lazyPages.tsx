import { lazyWithReload } from '../../app/lazyWithReload'
import { LazyPage } from '../../app/LazyPage'

const AuditLogPageLazy = lazyWithReload(() => import('./AuditLogPage').then((m) => ({ default: m.AuditLogPage })))

export function AuditLogPageRoute() {
  return (
    <LazyPage>
      <AuditLogPageLazy />
    </LazyPage>
  )
}
