import { useCallback, useEffect, useState } from 'react'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { Alert, Button, Loading, PageHeader } from '../../app/ui'
import { formatDate, formatRelative } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import {
  ListingsCard,
  MembersCard,
  MessagesCard,
  MlCard,
  PaymentsCard,
  ReportsCard,
  ReviewsCard,
  SystemCard,
  TradeCard,
} from './DashboardCards'
import { dashboardError } from './errors'
import { DEFAULT_PERIOD, PERIOD_LABELS, PERIODS, type DashboardPeriod, type DashboardResponse } from './types'
import '../listings/listings.css'
import './admin-dashboard.css'

// How old the database numbers are: the API caches them for a short time. Measured between two server
// times (generatedAt and to), so the browser's clock does not matter.
function ageInSeconds(data: DashboardResponse): number {
  return Math.max(0, Math.round((Date.parse(data.to) - Date.parse(data.generatedAt)) / 1000))
}

// Admin: the key numbers of the whole site on one page, with links to the admin pages that have the details.
export function AdminDashboardPage() {
  const t = useT()
  const [period, setPeriod] = useState<DashboardPeriod>(DEFAULT_PERIOD)
  const [data, setData] = useState<DashboardResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [reloads, setReloads] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<DashboardResponse>(`/admin/dashboard?period=${period}`, { signal: controller.signal })
      .then((result) => {
        setData(result)
        setError(null)
        setLoading(false)
      })
      .catch((err: unknown) => {
        if (isAbort(err)) return
        setError(dashboardError(err))
        setLoading(false)
      })
    return () => controller.abort()
  }, [period, reloads])

  const refresh = useCallback(() => {
    setLoading(true)
    setReloads((n) => n + 1)
  }, [])

  const choosePeriod = useCallback(
    (next: DashboardPeriod) => {
      if (next === period) return
      setLoading(true)
      setPeriod(next)
    },
    [period],
  )

  return (
    <div className="listings-page admin-dashboard">
      <PageHeader eyebrow={t('dashboard.eyebrow')} title={t('dashboard.title')} lead={t('dashboard.lead')} />
      <div className="admin-dashboard__toolbar">
        <div className="stats__periods" role="group" aria-label={t('dashboard.period')}>
          {PERIODS.map((p) => (
            <button
              key={p}
              type="button"
              className={`stats__tab${p === period ? ' is-active' : ''}`}
              aria-pressed={p === period}
              onClick={() => choosePeriod(p)}
            >
              {t(PERIOD_LABELS[p])}
            </button>
          ))}
        </div>
        <Button variant="secondary" size="sm" onClick={refresh} loading={loading && data !== null}>
          {t('dashboard.refresh')}
        </Button>
      </div>
      {data !== null && (
        <p className="admin-dashboard__note">
          {t('dashboard.range', {
            from: formatDate(data.from, { dateStyle: 'medium' }),
            to: formatDate(data.to, { dateStyle: 'medium' }),
          })}{' '}
          {t('dashboard.generatedAt', {
            time: formatDate(data.generatedAt, { timeStyle: 'medium' }),
            age: formatRelative(-ageInSeconds(data), 'second'),
          })}
        </p>
      )}
      {error && <Alert tone="error">{error}</Alert>}
      {!error && loading && data === null && <Loading text={t('dashboard.loading')} />}

      {data !== null && (
        <div className="admin-dashboard__grid" aria-busy={loading}>
          <ListingsCard listings={data.listings} />
          <MembersCard members={data.members} />
          <ReportsCard reports={data.reports} />
          <MessagesCard messages={data.messages} />
          <TradeCard trade={data.trade} />
          <PaymentsCard payments={data.payments} />
          <ReviewsCard reviews={data.reviews} />
          <MlCard ml={data.ml} />
          <SystemCard system={data.system} />
        </div>
      )}
    </div>
  )
}
