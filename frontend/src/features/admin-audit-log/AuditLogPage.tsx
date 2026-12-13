import { Alert, Button, EmptyState, Loading, PageHeader } from '../../app/ui'
import { formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { AuditLogFilters } from './AuditLogFilters'
import { AuditLogResults } from './AuditLogResults'
import { useAuditLog } from './useAuditLog'
import '../listings/listings.css'
import '../admin-ml/admin-ml.css'
import './admin-audit-log.css'

// Admin: the audit log (who did what, on what, when), newest first, filtered and paged by the API.
export function AuditLogPage() {
  const t = useT()
  const { filters, page, setPage, data, error, loading, rangeInvalid, hasFilters, change, reset, refresh } = useAuditLog()

  return (
    <div className="listings-page admin-ml admin-ml--wide audit-log">
      <PageHeader eyebrow={t('auditLog.eyebrow')} title={t('auditLog.title')} lead={t('auditLog.lead')} />

      <AuditLogFilters filters={filters} rangeInvalid={rangeInvalid} onChange={change} />

      <div className="admin-ml__toolbar">
        <Button variant="secondary" onClick={refresh} loading={loading && data !== null}>
          {t('auditLog.refresh')}
        </Button>
        {hasFilters && (
          <Button variant="ghost" onClick={reset}>
            {t('auditLog.filter.reset')}
          </Button>
        )}
        {data !== null && !rangeInvalid && (
          <span className="audit-log__count">
            {data.totalCount === 1 ? t('auditLog.countOne') : t('auditLog.countMany', { count: formatNumber(data.totalCount) })}
          </span>
        )}
        <span className="admin-ml__note">{t('auditLog.readOnlyNote')}</span>
      </div>

      {error && <Alert tone="error">{error}</Alert>}
      {loading && data === null && <Loading text={t('auditLog.loading')} />}
      {!error &&
        !loading &&
        !rangeInvalid &&
        data?.totalCount === 0 &&
        (hasFilters ? (
          <EmptyState title={t('auditLog.noMatchTitle')}>{t('auditLog.noMatchText')}</EmptyState>
        ) : (
          <EmptyState title={t('auditLog.emptyTitle')}>{t('auditLog.emptyText')}</EmptyState>
        ))}

      {!error && !rangeInvalid && data !== null && data.items.length > 0 && (
        <AuditLogResults items={data.items} page={page} totalPages={data.totalPages} onPageChange={setPage} />
      )}
    </div>
  )
}
