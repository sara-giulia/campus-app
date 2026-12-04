import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { useAuth } from '../../app/auth/AuthContext'
import { Alert, Badge, Button, EmptyState, ButtonLink, Loading, PageHeader, Pagination } from '../../app/ui'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { formatDate, formatRon } from '../../i18n/format'
import { placeListingError } from './errors'
import { useCategories } from './categories'
import { ListingStats } from './ListingStats'
import {
  CONDITION_LABELS,
  LISTING_STATUS_LABELS,
  type ListingStatus,
  type ListingSummary,
} from './types'
import { useDuplicateCheck } from './useDuplicateCheck'
import './listings.css'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

const PAGE_SIZE = 10

// GET /members/me/listings also sends expiresAt (null for a draft that was never published),
// reservedPrice (what the active reservation's buyer pays, null without one) and promotedUntil
// (end of the paid 7-day window, null when the listing is not currently promoted).
type MyListingItem = ListingSummary & {
  expiresAt: string | null
  reservedPrice: number | null
  promotedUntil: string | null
}
type MyListingsResponse = { items: MyListingItem[]; count: number }
type PromoteListingResponse = { sessionId: string; url: string }

const DAY_MS = 24 * 60 * 60 * 1000

// "Expiră în X zile" for an active listing; the last day reads "Expiră azi".
function expiryText(expiresAt: string): string {
  const days = Math.ceil((new Date(expiresAt).getTime() - Date.now()) / DAY_MS)
  if (days <= 0) return translate('myListings.expiresToday')
  if (days === 1) return translate('myListings.expiresTomorrow')
  return translate(days < 20 ? 'myListings.expiresIn' : 'myListings.expiresInDe', { days })
}

function isPromoted(promotedUntil: string | null): boolean {
  return promotedUntil !== null && new Date(promotedUntil).getTime() > Date.now()
}

function statusTone(status: ListingStatus): 'neutral' | 'success' | 'warning' | 'danger' | 'accent' {
  switch (status) {
    case 'Active':
      return 'success'
    case 'Reserved':
      return 'warning'
    case 'Sold':
      return 'accent'
    case 'Hidden':
    case 'Expired':
      return 'danger'
    default:
      return 'neutral'
  }
}

export function MyListingsPage() {
  const t = useT()
  const { labelOf } = useCategories()
  const { user } = useAuth()
  const [items, setItems] = useState<MyListingItem[] | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  const [deletingId, setDeletingId] = useState<string | null>(null)
  const [publishingId, setPublishingId] = useState<string | null>(null)
  const [renewingId, setRenewingId] = useState<string | null>(null)
  const [promotingId, setPromotingId] = useState<string | null>(null)
  const [rowError, setRowError] = useState<Record<string, string | null>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [statsId, setStatsId] = useState<string | null>(null)
  const { confirmPublish, dialog } = useDuplicateCheck()
  // Stripe Checkout redirects back to /my/listings?promoted=1 (success) or ?promoted=0 (cancel);
  // the paid promotion is actually applied by the Stripe webhook a few seconds later, so the success
  // text says "pending" rather than "done".
  const [searchParams, setSearchParams] = useSearchParams()
  const promoted = searchParams.get('promoted')

  useEffect(() => {
    if (!user) return
    const controller = new AbortController()
    api
      .get<MyListingsResponse>('/members/me/listings', { signal: controller.signal })
      .then((data) => {
        setItems(data.items)
      })
      .catch((err: unknown) => {
        if (err instanceof DOMException && err.name === 'AbortError') return
        if (err instanceof ApiError) {
          setLoadError(err.code === 'Network.Unreachable' ? translate('common.networkUnreachable') : err.message)
        } else {
          setLoadError(translate('common.unexpectedError'))
        }
      })
    return () => controller.abort()
  }, [user])

  async function reloadMine() {
    if (!user) return
    try {
      const data = await api.get<MyListingsResponse>('/members/me/listings')
      setItems(data.items)
    } catch (err) {
      if (err instanceof ApiError) {
        setFormError(err.code === 'Network.Unreachable' ? translate('common.networkUnreachable') : err.message)
      } else {
        setFormError(translate('common.unexpectedError'))
      }
    }
  }

  async function handleDelete(listing: ListingSummary) {
    if (!window.confirm(t('myListings.confirmDelete', { title: listing.title }))) return
    setDeletingId(listing.id)
    setRowError((prev) => ({ ...prev, [listing.id]: null }))
    setFormError(null)
    try {
      await api.delete<void>(`/listings/${listing.id}`)
      await reloadMine()
    } catch (err) {
      if (err instanceof ApiError) {
        const message = placeListingError(err).form ?? err.message
        setRowError((prev) => ({ ...prev, [listing.id]: message }))
      } else {
        setFormError(translate('common.unexpectedError'))
      }
    } finally {
      setDeletingId(null)
    }
  }

  async function handlePublish(listing: ListingSummary) {
    setPublishingId(listing.id)
    setRowError((prev) => ({ ...prev, [listing.id]: null }))
    setFormError(null)
    try {
      // "Renunță": the draft stays as it is. The old listing renewed: the list shows it Active again.
      const decision = await confirmPublish(listing.id)
      if (decision === 'cancel') return
      if (decision === 'publish') await api.post<void>(`/listings/${listing.id}/publish`)
      await reloadMine()
    } catch (err) {
      if (err instanceof ApiError) {
        const message =
          err.code === 'Listing.CategoryInactive'
            ? t('myListings.categoryInactivePublish')
            : (placeListingError(err).form ?? err.message)
        setRowError((prev) => ({ ...prev, [listing.id]: message }))
      } else {
        setFormError(translate('common.unexpectedError'))
      }
    } finally {
      setPublishingId(null)
    }
  }

  async function handleRenew(listing: ListingSummary) {
    setRenewingId(listing.id)
    setRowError((prev) => ({ ...prev, [listing.id]: null }))
    setFormError(null)
    try {
      await api.post<void>(`/listings/${listing.id}/renew`)
      await reloadMine()
    } catch (err) {
      if (err instanceof ApiError) {
        const message =
          err.code === 'Listing.CategoryInactive'
            ? t('myListings.categoryInactiveRenew')
            : (placeListingError(err).form ?? err.message)
        setRowError((prev) => ({ ...prev, [listing.id]: message }))
      } else {
        setFormError(translate('common.unexpectedError'))
      }
    } finally {
      setRenewingId(null)
    }
  }

  // The backend creates a Stripe Checkout session and returns its hosted URL; we redirect the
  // browser to it, Stripe charges the card, then Stripe sends the user back to the SuccessUrl
  // configured on the API (which brings them back to this page with ?promoted=1).
  async function handlePromote(listing: ListingSummary) {
    setPromotingId(listing.id)
    setRowError((prev) => ({ ...prev, [listing.id]: null }))
    setFormError(null)
    try {
      const response = await api.post<PromoteListingResponse>(`/listings/${listing.id}/promote`)
      window.location.href = response.url
    } catch (err) {
      if (err instanceof ApiError) {
        const message =
          err.code === 'Payment.StripeNotConfigured'
            ? t('myListings.promoteUnavailable')
            : (placeListingError(err).form ?? err.message)
        setRowError((prev) => ({ ...prev, [listing.id]: message }))
      } else {
        setFormError(translate('common.unexpectedError'))
      }
      setPromotingId(null)
    }
  }

  function dismissPromotedBanner() {
    const next = new URLSearchParams(searchParams)
    next.delete('promoted')
    setSearchParams(next, { replace: true })
  }

  if (items === null && loadError === null) return <Loading text={t('myListings.loading')} />

  if (loadError) {
    return (
      <div className="listings-page">
        <PageHeader eyebrow={t('myListings.eyebrow')} title={t('myListings.title')} />
        <Alert tone="error">{loadError}</Alert>
      </div>
    )
  }

  const all = items ?? []
  const totalPages = Math.max(1, Math.ceil(all.length / PAGE_SIZE))
  const safePage = Math.min(page, totalPages)
  const visible = all.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE)

  return (
    <div className="listings-page">
      <PageHeader
        eyebrow={t('myListings.eyebrow')}
        title={t('myListings.title')}
        lead={t('myListings.lead')}
        actions={<ButtonLink to="/listings/new">{t('myListings.publishNew')}</ButtonLink>}
      />

      {promoted === '1' && (
        <div className="listing-row__banner">
          <Alert tone="success">{t('myListings.promoteSuccess')}</Alert>
          <Button variant="secondary" size="sm" onClick={dismissPromotedBanner}>
            {t('myListings.dismissBanner')}
          </Button>
        </div>
      )}
      {promoted === '0' && (
        <div className="listing-row__banner">
          <Alert tone="info">{t('myListings.promoteCancelled')}</Alert>
          <Button variant="secondary" size="sm" onClick={dismissPromotedBanner}>
            {t('myListings.dismissBanner')}
          </Button>
        </div>
      )}

      {formError && <Alert tone="error">{formError}</Alert>}

      {all.length === 0 ? (
        <EmptyState
          illustration={EMPTY_ILLUSTRATION}
          title={t('myListings.emptyTitle')}
          action={<ButtonLink to="/listings/new">{t('myListings.emptyAction')}</ButtonLink>}
        >
          {t('myListings.emptyText')}
        </EmptyState>
      ) : (
        <div className="listings-list">
          {visible.map((listing) => (
            <article key={listing.id} className="listing-row">
              <div>
                <h2 className="listing-row__title">{listing.title}</h2>
                <div className="listing-row__meta">
                  <Badge tone={statusTone(listing.status)}>{LISTING_STATUS_LABELS[listing.status]}</Badge>
                  <span>{labelOf(listing.category)}</span>
                  <span>·</span>
                  <span>{CONDITION_LABELS[listing.condition]}</span>
                  <span>·</span>
                  <span className="listing-row__price">{formatRon(listing.price)}</span>
                  {listing.status === 'Reserved' && listing.reservedPrice !== null && listing.reservedPrice !== listing.price && (
                    <>
                      <span>·</span>
                      <span>{t('myListings.reservedAt', { price: formatRon(listing.reservedPrice) })}</span>
                    </>
                  )}
                  {listing.status === 'Active' && listing.expiresAt && (
                    <>
                      <span>·</span>
                      <span>{expiryText(listing.expiresAt)}</span>
                    </>
                  )}
                  {isPromoted(listing.promotedUntil) && (
                    <>
                      <span>·</span>
                      <Badge tone="accent">
                        {t('myListings.promotedUntil', {
                          date: formatDate(listing.promotedUntil!, { day: '2-digit', month: 'short' }),
                        })}
                      </Badge>
                    </>
                  )}
                </div>
              </div>
              <div className="listing-row__actions">
                {listing.status === 'Draft' && (
                  <Button
                    size="sm"
                    disabled={publishingId === listing.id || deletingId === listing.id}
                    loading={publishingId === listing.id}
                    onClick={() => {
                      void handlePublish(listing)
                    }}
                  >
                    {publishingId === listing.id ? t('myListings.publishing') : t('myListings.publish')}
                  </Button>
                )}
                {listing.status === 'Active' && !isPromoted(listing.promotedUntil) && (
                  <Button
                    size="sm"
                    variant="secondary"
                    disabled={promotingId === listing.id || deletingId === listing.id}
                    loading={promotingId === listing.id}
                    onClick={() => {
                      void handlePromote(listing)
                    }}
                  >
                    {promotingId === listing.id ? t('myListings.promoting') : t('myListings.promote')}
                  </Button>
                )}
                {listing.status === 'Expired' && (
                  <Button
                    size="sm"
                    disabled={renewingId === listing.id || deletingId === listing.id}
                    loading={renewingId === listing.id}
                    onClick={() => {
                      void handleRenew(listing)
                    }}
                  >
                    {renewingId === listing.id ? t('myListings.renewing') : t('myListings.renew')}
                  </Button>
                )}
                <Button
                  variant="secondary"
                  size="sm"
                  aria-expanded={statsId === listing.id}
                  onClick={() => setStatsId(statsId === listing.id ? null : listing.id)}
                >
                  {t('myListings.stats')}
                </Button>
                <ButtonLink to={`/my/listings/${listing.id}/edit`} variant="secondary" size="sm">
                  {t('myListings.edit')}
                </ButtonLink>
                <Button
                  variant="danger"
                  size="sm"
                  disabled={deletingId === listing.id}
                  loading={deletingId === listing.id}
                  onClick={() => {
                    void handleDelete(listing)
                  }}
                >
                  {deletingId === listing.id ? t('myListings.deleting') : t('myListings.delete')}
                </Button>
              </div>
              {statsId === listing.id && (
                <div className="listing-row__stats">
                  <ListingStats listingId={listing.id} />
                </div>
              )}
              {rowError[listing.id] && (
                <div className="listing-row__inline-error">
                  <Alert tone="error">{rowError[listing.id]}</Alert>
                </div>
              )}
            </article>
          ))}

          <div className="listings-page__footer">
            <Pagination page={safePage} totalPages={totalPages} onChange={setPage} />
          </div>
        </div>
      )}
      {dialog}
    </div>
  )
}
