import { Card, Pagination } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { TableCard } from '../admin-ml/TableCard'
import { Actor, EntryCard, Target, When } from './AuditLogEntryViews'
import { ACTION_LABELS, type AuditLogItem } from './types'

type Props = {
  items: AuditLogItem[]
  page: number
  totalPages: number
  onPageChange: (page: number) => void
}

// Both views of the paged audit log: a wide table (used on desktop) and a stack of cards (used
// on phones). The CSS shows only one of them at a time. Pagination follows underneath both.
export function AuditLogResults({ items, page, totalPages, onPageChange }: Props) {
  const t = useT()
  return (
    <>
      {/* The table on a wide screen, one stacked card per entry on a phone (only one of them is shown). */}
      <div className="audit-log__table-view">
        <TableCard title={t('auditLog.entries')}>
          <thead>
            <tr>
              <th scope="col" className="audit-log__col-time">
                {t('auditLog.col.time')}
              </th>
              <th scope="col" className="audit-log__col-actor">
                {t('auditLog.col.actor')}
              </th>
              <th scope="col" className="audit-log__col-action">
                {t('auditLog.col.action')}
              </th>
              <th scope="col" className="audit-log__col-target">
                {t('auditLog.col.target')}
              </th>
              <th scope="col">{t('auditLog.col.details')}</th>
            </tr>
          </thead>
          <tbody>
            {items.map((item) => (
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
          {items.map((item) => (
            <EntryCard key={item.id} item={item} />
          ))}
        </ul>
      </Card>
      <Pagination page={page} totalPages={totalPages} onChange={onPageChange} />
    </>
  )
}
