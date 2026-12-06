import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { Alert, Badge, Button, Card, EmptyState, Loading, PageHeader, Pagination, TextField } from '../../app/ui'
import { formatDate, formatNumber } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { TableCard } from '../admin-ml/TableCard'
import { auditLogError } from './errors'
import {
  ACTION_LABELS,
  AUDIT_ACTION_GROUPS,
  AUDIT_TARGET_TYPES,
  ROLE_LABELS,
  TARGET_TYPE_LABELS,
  type AuditActorRole,
  type AuditLogItem,
  type GetAuditLogResponse,
} from './types'
import '../listings/listings.css'
import '../admin-ml/admin-ml.css'
import './admin-audit-log.css'

const PAGE_SIZE = 20

interface Filters {
  action: string
  targetType: string
  // "YYYY-MM-DD" from <input type="date">, both inclusive, in the browser's time zone.
  from: string
  to: string
}

const NO_FILTERS: Filters = { action: '', targetType: '', from: '', to: '' }

// "2026-11-30" → that day's local midnight (or its last millisecond), as an ISO moment for the API.
function localDayBound(day: string, end: boolean): string {
  const [y, m, d] = day.split('-').map(Number)
  const date = end ? new Date(y, m - 1, d, 23, 59, 59, 999) : new Date(y, m - 1, d)
  return date.toISOString()
}

function buildQuery(filters: Filters, page: number): string {
  const q = new URLSearchParams()
  q.set('page', String(page))
  q.set('pageSize', String(PAGE_SIZE))
  if (filters.action) q.set('action', filters.action)
  if (filters.targetType) q.set('targetType', filters.targetType)
  if (filters.from) q.set('from', localDayBound(filters.from, false))
  if (filters.to) q.set('to', localDayBound(filters.to, true))
  return q.toString()
}

// Admin: the audit log (who did what, on what, when), newest first, filtered and paged by the API.
// Filters live in component state, like the other admin pages (none of them keeps state in the URL).
export function AuditLogPage() {
  const t = useT()
  const [filters, setFilters] = useState<Filters>(NO_FILTERS)
  const [page, setPage] = useState(1)
  const [reloads, setReloads] = useState(0)
  // Each answer is kept with the request it belongs to, so "loading" is simply "the last answer is not for this request".
  const [result, setResult] = useState<{ key: string; data: GetAuditLogResponse } | null>(null)
  const [failure, setFailure] = useState<{ key: string; message: string } | null>(null)

  const rangeInvalid = filters.from !== '' && filters.to !== '' && filters.from > filters.to
  const query = buildQuery(filters, page)
  const requestKey = `${query}#${reloads}`

  useEffect(() => {
    if (rangeInvalid) return
    const controller = new AbortController()
    api
      .get<GetAuditLogResponse>(`/admin/audit-log?${query}`, { signal: controller.signal })
      .then((data) => {
        setResult({ key: requestKey, data })
        setFailure(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setFailure({ key: requestKey, message: auditLogError(err) })
      })
    return () => controller.abort()
  }, [query, requestKey, rangeInvalid])

  const data = result?.data ?? null
  const error = failure?.key === requestKey ? failure.message : null
  const loading = !rangeInvalid && error === null && result?.key !== requestKey
  const hasFilters = filters.action !== '' || filters.targetType !== '' || filters.from !== '' || filters.to !== ''

  const change = useCallback((patch: Partial<Filters>) => {
    setFilters((f) => ({ ...f, ...patch }))
    setPage(1)
  }, [])

  const reset = useCallback(() => {
    setFilters(NO_FILTERS)
    setPage(1)
  }, [])

  const refresh = useCallback(() => setReloads((n) => n + 1), [])

  return (
    <div className="listings-page admin-ml admin-ml--wide audit-log">
      <PageHeader eyebrow={t('auditLog.eyebrow')} title={t('auditLog.title')} lead={t('auditLog.lead')} />

      <div className="audit-log__filters">
        <SelectField label={t('auditLog.filter.action')} value={filters.action} onChange={(action) => change({ action })}>
          <option value="">{t('auditLog.filter.allActions')}</option>
          {AUDIT_ACTION_GROUPS.map((group) => (
            <optgroup key={group.label} label={t(group.label)}>
              {group.actions.map((action) => (
                <option key={action} value={action}>
                  {t(ACTION_LABELS[action])}
                </option>
              ))}
            </optgroup>
          ))}
        </SelectField>
        <SelectField
          label={t('auditLog.filter.targetType')}
          value={filters.targetType}
          onChange={(targetType) => change({ targetType })}
        >
          <option value="">{t('auditLog.filter.allTargets')}</option>
          {AUDIT_TARGET_TYPES.map((type) => (
            <option key={type} value={type}>
              {t(TARGET_TYPE_LABELS[type])}
            </option>
          ))}
        </SelectField>
        <TextField
          label={t('auditLog.filter.from')}
          type="date"
          value={filters.from}
          max={filters.to || undefined}
          onChange={(e) => change({ from: e.target.value })}
        />
        <TextField
          label={t('auditLog.filter.to')}
          type="date"
          value={filters.to}
          min={filters.from || undefined}
          onChange={(e) => change({ to: e.target.value })}
          error={rangeInvalid ? t('auditLog.error.InvalidRange') : null}
        />
      </div>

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
      {!error && !loading && !rangeInvalid && data?.totalCount === 0 &&
        (hasFilters ? (
          <EmptyState title={t('auditLog.noMatchTitle')}>{t('auditLog.noMatchText')}</EmptyState>
        ) : (
          <EmptyState title={t('auditLog.emptyTitle')}>{t('auditLog.emptyText')}</EmptyState>
        ))}

      {!error && !rangeInvalid && data !== null && data.items.length > 0 && (
        <>
          {/* The table on a wide screen, one stacked card per entry on a phone (only one of them is shown). */}
          <div className="audit-log__table-view">
            <TableCard title={t('auditLog.entries')}>
              <thead>
                <tr>
                  <th scope="col" className="audit-log__col-time">{t('auditLog.col.time')}</th>
                  <th scope="col" className="audit-log__col-actor">{t('auditLog.col.actor')}</th>
                  <th scope="col" className="audit-log__col-action">{t('auditLog.col.action')}</th>
                  <th scope="col" className="audit-log__col-target">{t('auditLog.col.target')}</th>
                  <th scope="col">{t('auditLog.col.details')}</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((item) => (
                  <tr key={item.id}>
                    <td>
                      <When iso={item.occurredAt} />
                    </td>
                    <td>
                      <Actor item={item} />
                    </td>
                    <td>{t(ACTION_LABELS[item.action])}</td>
                    <td>
                      <Target item={item} />
                    </td>
                    <td className="audit-log__details">{item.details ?? '–'}</td>
                  </tr>
                ))}
              </tbody>
            </TableCard>
          </div>
          <Card className="listings-card audit-log__cards-view">
            <h2 className="admin-ml__section-title">{t('auditLog.entries')}</h2>
            <ul className="audit-log__cards">
              {data.items.map((item) => (
                <EntryCard key={item.id} item={item} />
              ))}
            </ul>
          </Card>
          <Pagination page={page} totalPages={data.totalPages} onChange={setPage} />
        </>
      )}
    </div>
  )
}

function SelectField({
  label,
  value,
  onChange,
  children,
}: {
  label: string
  value: string
  onChange: (value: string) => void
  children: ReactNode
}) {
  return (
    <label className="field">
      <span className="field__label">{label}</span>
      <select className="field__input audit-log__select" value={value} onChange={(e) => onChange(e.target.value)}>
        {children}
      </select>
    </label>
  )
}

const ROLE_TONES: Record<AuditActorRole, 'neutral' | 'accent' | 'warning'> = {
  Member: 'neutral',
  Admin: 'accent',
  System: 'warning',
}

// The member's current name (linked to their page), or "System" / "Deleted member" when there is no name.
function Actor({ item }: { item: AuditLogItem }) {
  const t = useT()
  let name: ReactNode
  if (item.actorName !== null && item.actorId !== null) {
    name = <Link to={`/members/${item.actorId}`}>{item.actorName}</Link>
  } else if (item.actorRole === 'System' || item.actorId === null) {
    name = <span className="audit-log__muted">{t('auditLog.actor.system')}</span>
  } else {
    name = <span className="audit-log__muted">{t('auditLog.actor.deleted')}</span>
  }
  return (
    <span className="audit-log__actor">
      {name}
      <Badge tone={ROLE_TONES[item.actorRole]}>{t(ROLE_LABELS[item.actorRole])}</Badge>
    </span>
  )
}

// Listings and members have a page; the other targets (category, pickup point, payment) are shown as text.
function Target({ item }: { item: AuditLogItem }) {
  const t = useT()
  const shortId = item.targetId.length > 12 ? `${item.targetId.slice(0, 8)}…` : item.targetId
  let href: string | null = null
  if (item.targetType === 'Listing') href = `/listings/${item.targetId}`
  else if (item.targetType === 'Member' && item.action !== 'MemberDeleted') href = `/members/${item.targetId}`
  const id = (
    <span className="audit-log__id" title={item.targetId}>
      {shortId}
    </span>
  )
  return (
    <span className="audit-log__target">
      <span>{t(TARGET_TYPE_LABELS[item.targetType])}</span>
      {href ? (
        <Link to={href} aria-label={`${t(TARGET_TYPE_LABELS[item.targetType])} ${item.targetId}`}>
          {id}
        </Link>
      ) : (
        id
      )}
    </span>
  )
}

// One entry on a phone: the action and the time on top, then the actor, the target and the details.
function EntryCard({ item }: Readonly<{ item: AuditLogItem }>) {
  const t = useT()
  return (
    <li className="audit-log__card">
      <div className="audit-log__card-head">
        <span className="audit-log__card-action">{t(ACTION_LABELS[item.action])}</span>
        <When iso={item.occurredAt} />
      </div>
      <dl className="audit-log__card-facts">
        <div>
          <dt>{t('auditLog.col.actor')}</dt>
          <dd>
            <Actor item={item} />
          </dd>
        </div>
        <div>
          <dt>{t('auditLog.col.target')}</dt>
          <dd>
            <Target item={item} />
          </dd>
        </div>
        {item.details && (
          <div>
            <dt>{t('auditLog.col.details')}</dt>
            <dd className="audit-log__details">{item.details}</dd>
          </div>
        )}
      </dl>
    </li>
  )
}

// Local date and time, with seconds (several entries can share a minute). The date and the time are two
// unbreakable parts, so a narrow column puts the time on a second line instead of breaking inside the date.
function When({ iso }: Readonly<{ iso: string }>) {
  return (
    <time className="audit-log__time" dateTime={iso}>
      <span>{formatDate(iso, { year: 'numeric', month: 'short', day: 'numeric' })}</span>{' '}
      <span>{formatDate(iso, { hour: '2-digit', minute: '2-digit', second: '2-digit' })}</span>
    </time>
  )
}
