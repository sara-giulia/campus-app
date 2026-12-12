import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { Badge } from '../../app/ui'
import { formatDate } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { ACTION_LABELS, ROLE_LABELS, TARGET_TYPE_LABELS, type AuditLogItem } from './types'
import { ROLE_TONES } from './auditLogQuery'

// The member's current name (linked to their page), or "System" / "Deleted member" when there is no name.
export function Actor({ item }: { item: AuditLogItem }) {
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
export function Target({ item }: { item: AuditLogItem }) {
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
export function EntryCard({ item }: Readonly<{ item: AuditLogItem }>) {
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
export function When({ iso }: Readonly<{ iso: string }>) {
  return (
    <time className="audit-log__time" dateTime={iso}>
      <span>{formatDate(iso, { year: 'numeric', month: 'short', day: 'numeric' })}</span>{' '}
      <span>{formatDate(iso, { hour: '2-digit', minute: '2-digit', second: '2-digit' })}</span>
    </time>
  )
}
