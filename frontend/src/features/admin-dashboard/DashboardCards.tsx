import type { ReactNode } from 'react'
import { Badge, ButtonLink, Card } from '../../app/ui'
import { formatDate, formatNumber, formatRon } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import type { TKey } from '../../i18n/ro'
import {
  MODEL_LABELS,
  RUN_STATUS_LABELS,
  RUN_STATUS_TONES,
  VERSION_STATUS_LABELS,
  VERSION_STATUS_TONES,
} from '../admin-ml/modelTypes'
import {
  HEALTH_LABELS,
  HEALTH_TONES,
  type DashboardCollected,
  type DashboardListings,
  type DashboardMembers,
  type DashboardMessages,
  type DashboardMl,
  type DashboardPayments,
  type DashboardReports,
  type DashboardRetrainingRun,
  type DashboardReviews,
  type DashboardSystem,
  type DashboardTrade,
} from './types'

// A link to an existing admin page.
interface CardLink {
  to: string
  label: TKey
}

const DATE_TIME: Intl.DateTimeFormatOptions = { dateStyle: 'medium', timeStyle: 'short' }

function DashboardCard({
  title,
  note,
  links = [],
  children,
}: Readonly<{ title: string; note?: string; links?: readonly CardLink[]; children: ReactNode }>) {
  const t = useT()
  return (
    <Card className="admin-dashboard__card">
      <h2 className="admin-dashboard__card-title">{title}</h2>
      {note && <p className="admin-dashboard__card-note">{note}</p>}
      {children}
      {links.length > 0 && (
        <div className="admin-dashboard__links">
          {links.map((link) => (
            <ButtonLink key={link.to} to={link.to} variant="secondary" size="sm">
              {t(link.label)}
            </ButtonLink>
          ))}
        </div>
      )}
    </Card>
  )
}

function Stats({ children }: Readonly<{ children: ReactNode }>) {
  return <dl className="admin-dashboard__stats">{children}</dl>
}

function Stat({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  return (
    <div className="admin-dashboard__stat">
      <dt>{label}</dt>
      <dd>{children}</dd>
    </div>
  )
}

function count(value: number): string {
  return formatNumber(value)
}

function percent(rate: number): string {
  return formatNumber(rate, { style: 'percent', maximumFractionDigits: 2 })
}

// Stripe amounts are in the smallest unit of the currency (bani for RON).
function money(collected: DashboardCollected): string {
  return formatNumber(collected.amountMinor / 100, { style: 'currency', currency: collected.currency.toUpperCase() })
}

export function ListingsCard({ listings }: Readonly<{ listings: DashboardListings }>) {
  const t = useT()
  const byStatus = listings.byStatus
  return (
    <DashboardCard title={t('dashboard.listings.title')} links={[{ to: '/admin/moderation', label: 'menu.moderation' }]}>
      <Stats>
        <Stat label={t('dashboard.listings.new')}>{count(listings.new)}</Stat>
        <Stat label={t('dashboard.listings.active')}>{count(byStatus.active)}</Stat>
        <Stat label={t('dashboard.listings.reserved')}>{count(byStatus.reserved)}</Stat>
        <Stat label={t('dashboard.listings.sold')}>{count(byStatus.sold)}</Stat>
        <Stat label={t('dashboard.listings.draft')}>{count(byStatus.draft)}</Stat>
        <Stat label={t('dashboard.listings.hidden')}>{count(byStatus.hidden)}</Stat>
        <Stat label={t('dashboard.listings.expired')}>{count(byStatus.expired)}</Stat>
        <Stat label={t('dashboard.listings.promotedNow')}>{count(listings.promotedNow)}</Stat>
      </Stats>
    </DashboardCard>
  )
}

export function MembersCard({ members }: Readonly<{ members: DashboardMembers }>) {
  const t = useT()
  return (
    <DashboardCard title={t('dashboard.members.title')} links={[{ to: '/admin/members', label: 'menu.reportedMembers' }]}>
      <Stats>
        <Stat label={t('dashboard.members.new')}>{count(members.new)}</Stat>
        <Stat label={t('dashboard.members.total')}>{count(members.total)}</Stat>
        <Stat label={t('dashboard.members.suspendedNow')}>{count(members.suspendedNow)}</Stat>
        <Stat label={t('dashboard.members.admins')}>{count(members.admins)}</Stat>
      </Stats>
    </DashboardCard>
  )
}

export function ReportsCard({ reports }: Readonly<{ reports: DashboardReports }>) {
  const t = useT()
  return (
    <DashboardCard
      title={t('dashboard.reports.title')}
      links={[
        { to: '/admin/moderation', label: 'menu.moderation' },
        { to: '/admin/members', label: 'menu.reportedMembers' },
      ]}
    >
      <Stats>
        <Stat label={t('dashboard.reports.newInPeriod')}>{count(reports.newInPeriod)}</Stat>
        <Stat label={t('dashboard.reports.pendingListingReports')}>{count(reports.pendingListingReports)}</Stat>
        <Stat label={t('dashboard.reports.reportedListingsPending')}>{count(reports.reportedListingsPending)}</Stat>
        <Stat label={t('dashboard.reports.pendingMemberReports')}>{count(reports.pendingMemberReports)}</Stat>
        <Stat label={t('dashboard.reports.reportedMembersPending')}>{count(reports.reportedMembersPending)}</Stat>
      </Stats>
    </DashboardCard>
  )
}

export function MessagesCard({ messages }: Readonly<{ messages: DashboardMessages }>) {
  const t = useT()
  return (
    <DashboardCard title={t('dashboard.messages.title')}>
      <Stats>
        <Stat label={t('dashboard.messages.sent')}>{count(messages.sent)}</Stat>
        <Stat label={t('dashboard.messages.suspicious')}>{count(messages.suspicious)}</Stat>
        <Stat label={t('dashboard.messages.newConversations')}>{count(messages.newConversations)}</Stat>
      </Stats>
    </DashboardCard>
  )
}

export function TradeCard({ trade }: Readonly<{ trade: DashboardTrade }>) {
  const t = useT()
  return (
    <DashboardCard title={t('dashboard.trade.title')} links={[{ to: '/admin/price-accuracy', label: 'menu.priceAccuracy' }]}>
      <Stats>
        <Stat label={t('dashboard.trade.sales')}>{count(trade.sales)}</Stat>
        <Stat label={t('dashboard.trade.salesTotal')}>{formatRon(trade.salesTotal)}</Stat>
        <Stat label={t('dashboard.trade.newReservations')}>{count(trade.newReservations)}</Stat>
        <Stat label={t('dashboard.trade.activeReservations')}>{count(trade.activeReservations)}</Stat>
        <Stat label={t('dashboard.trade.newOffers')}>{count(trade.newOffers)}</Stat>
        <Stat label={t('dashboard.trade.acceptedOffers')}>{count(trade.acceptedOffers)}</Stat>
        <Stat label={t('dashboard.trade.pendingOffers')}>{count(trade.pendingOffers)}</Stat>
      </Stats>
    </DashboardCard>
  )
}

export function PaymentsCard({ payments }: Readonly<{ payments: DashboardPayments }>) {
  const t = useT()
  return (
    <DashboardCard title={t('dashboard.payments.title')}>
      <Stats>
        <Stat label={t('dashboard.payments.succeeded')}>{count(payments.succeeded)}</Stat>
        <Stat label={t('dashboard.payments.pending')}>{count(payments.pending)}</Stat>
        <Stat label={t('dashboard.payments.failed')}>{count(payments.failed)}</Stat>
        {payments.collected.length === 0 && <Stat label={t('dashboard.payments.collected')}>{count(0)}</Stat>}
        {payments.collected.map((c) => (
          <Stat key={c.currency} label={t('dashboard.payments.collectedIn', { currency: c.currency.toUpperCase() })}>
            {money(c)}
          </Stat>
        ))}
      </Stats>
    </DashboardCard>
  )
}

function averageRating(value: number | null, none: string): string {
  if (value === null) return none
  return `${formatNumber(value, { maximumFractionDigits: 2 })} / 5`
}

export function ReviewsCard({ reviews }: Readonly<{ reviews: DashboardReviews }>) {
  const t = useT()
  return (
    <DashboardCard title={t('dashboard.reviews.title')}>
      <Stats>
        <Stat label={t('dashboard.reviews.count')}>{count(reviews.count)}</Stat>
        <Stat label={t('dashboard.reviews.average')}>{averageRating(reviews.averageRating, t('dashboard.reviews.noRating'))}</Stat>
      </Stats>
    </DashboardCard>
  )
}

function LastRetraining({ run }: Readonly<{ run: DashboardRetrainingRun | null }>) {
  const t = useT()
  if (run === null) return <Stat label={t('dashboard.ml.lastRetraining')}>{t('dashboard.ml.noRun')}</Stat>
  return (
    <>
      <Stat label={t('dashboard.ml.lastRetraining')}>
        <Badge tone={RUN_STATUS_TONES[run.status]}>{t(RUN_STATUS_LABELS[run.status])}</Badge>
      </Stat>
      <Stat label={t('dashboard.ml.requestedAt')}>{formatDate(run.requestedAt, DATE_TIME)}</Stat>
      {run.finishedAt === null && <Stat label={t('dashboard.ml.progress')}>{percent(run.progress / 100)}</Stat>}
      {run.finishedAt !== null && <Stat label={t('dashboard.ml.finishedAt')}>{formatDate(run.finishedAt, DATE_TIME)}</Stat>}
    </>
  )
}

export function MlCard({ ml }: Readonly<{ ml: DashboardMl }>) {
  const t = useT()
  return (
    <DashboardCard title={t('dashboard.ml.title')} links={[{ to: '/admin/models', label: 'menu.models' }]}>
      <Stats>
        {ml.activeVersions.length === 0 && <Stat label={t('dashboard.ml.activeVersions')}>{t('dashboard.ml.noActive')}</Stat>}
        {ml.activeVersions.map((v) => (
          <Stat key={v.model} label={t('dashboard.ml.activeVersion', { model: t(MODEL_LABELS[v.model]) })}>
            {t('dashboard.ml.version', { version: v.version })}{' '}
            <Badge tone={VERSION_STATUS_TONES[v.status]}>{t(VERSION_STATUS_LABELS[v.status])}</Badge>
          </Stat>
        ))}
        <LastRetraining run={ml.lastRetraining} />
      </Stats>
    </DashboardCard>
  )
}

export function SystemCard({ system }: Readonly<{ system: DashboardSystem }>) {
  const t = useT()
  return (
    <DashboardCard
      title={t('dashboard.system.title')}
      note={t('dashboard.system.sinceRestart')}
      links={[
        { to: '/admin/metrics', label: 'menu.metrics' },
        { to: '/admin/audit-log', label: 'menu.auditLog' },
      ]}
    >
      <Stats>
        <Stat label={t('dashboard.system.health')}>
          <Badge tone={HEALTH_TONES[system.health]}>{t(HEALTH_LABELS[system.health])}</Badge>
        </Stat>
        {system.checks.map((check) => (
          <Stat key={check.name} label={t('dashboard.system.check', { name: check.name })}>
            <Badge tone={HEALTH_TONES[check.status]}>{t(HEALTH_LABELS[check.status])}</Badge>
          </Stat>
        ))}
        <Stat label={t('dashboard.system.requests')}>{count(system.requestsSinceStart)}</Stat>
        <Stat label={t('dashboard.system.errors')}>{count(system.errorsSinceStart)}</Stat>
        <Stat label={t('dashboard.system.errorRate')}>{percent(system.errorRate)}</Stat>
      </Stats>
    </DashboardCard>
  )
}
