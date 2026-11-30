import { lazy } from 'react'
import { LazyPage } from '../../app/LazyPage'

const AuditLogPageLazy = lazy(() => import('./AuditLogPage').then((m) => ({ default: m.AuditLogPage })))

export function AuditLogPageRoute() {
  return (
    <LazyPage>
      <AuditLogPageLazy />
    </LazyPage>
  )
}
