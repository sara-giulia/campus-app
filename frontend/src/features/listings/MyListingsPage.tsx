import { useEffect, useState, type MouseEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { useAuth } from '../../app/auth/AuthContext'
import { Alert, Badge, Button, ConfirmDialog, EmptyState, ButtonLink, Loading, PageHeader, Pagination } from '../../app/ui'
import { EMPTY_ILLUSTRATION, categoryIllustration } from '../../shared/illustrations'
import { PhotoWithFallback } from '../../shared/PhotoWithFallback'
import { ConfirmSaleButton } from './ConfirmSaleButton'
import { formatDate, formatRon } from '../../i18n/format'
import { placeListingError } from './errors'
import { photoSrc } from './photoSrc'
import { useCategories } from './categories'
import { ListingStats } from './ListingStats'
import {
  CONDITION_LABELS,
  LISTING_STATUS_LABELS,
  type Category,
  type Condition,
  type ListingStatus,
} from './types'
import { useDuplicateCheck } from './useDuplicateCheck'
import './listings.css'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

const PAGE_SIZE = 10

// GET /members/me/listings. category, condition and price are null only on a draft saved without them
// (a draft needs just a title). expiresAt: null for a draft that was never published. reservedPrice: what the
// buyer of the active reservation pays (an accepted offer's price, or the listing's price), null without an
// active reservation. reservationId: that reservation, which the seller confirms as sold. reservedByMemberId
// and reservedByName: the buyer of the active reservation, null without one. reservationConversationId: the
// seller's chat with that buyer about this listing; null when the buyer never messaged the seller (the name
// then shows as plain text). coverPhotoUrl: the thumbnail of the first photo (an AI illustration included, not the app's SVG),
// null without photos: the row then shows the category illustration. promotedUntil: end of the paid 7-day
// promotion, null when the listing is not currently promoted.
type MyListingItem = {
  id: string
  sellerId: string
  title: string
  category: Category | null
  condition: Condition | null
  price: number | null
  status: ListingStatus
  createdAt: string
  expiresAt: string | null
  reservedPrice: number | null
  reservationId: string | null
  reservedByMemberId: string | null
  reservedByName: string | null
  reservationConversationId: string | null
  coverPhotoUrl: string | null
  promotedUntil: string | null
}
type MyListingsResponse = { items: MyListingItem[]; count: number }
type PromoteListingResponse = { sessionId: string; url: string }

// What a draft still needs before it can be published, in the order of the form, as translated words.
function missingForPublish(listing: MyListingItem): string[] {
  const missing: string[] = []
  if (listing.category === null) missing.push(translate('myListings.missing.category'))
  if (listing.condition === null) missing.push(translate('myListings.missing.condition'))
  if (listing.price === null) missing.push(translate('myListings.missing.price'))
  return missing
}

const DAY_MS = 24 * 60 * 60 * 1000

// Where a row leads: the public page, or the form for a draft or a hidden listing (no public page for them).
function rowTarget(listing: MyListingItem): string {
  return listing.status === 'Draft' || listing.status === 'Hidden' ? `/my/listings/${listing.id}/edit` : `/listings/${listing.id}`
}

// A click on a button, a link or the open statistics does its own thing; anywhere else the row opens the listing.
const OWN_CLICK = 'a, button, input, textarea, select, label, .listing-row__stats, .listing-row__inline-error, dialog'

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
  const navigate = useNavigate()
  const [items, setItems] = useState<MyListingItem[] | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  const [deletingId, setDeletingId] = useState<string | null>(null)
  // The listing whose delete waits for the in-app confirmation, if any.
  const [confirmingDelete, setConfirmingDelete] = useState<MyListingItem | null>(null)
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

  // Runs after the seller confirmed in the dialog; the row shows the progress and any error.
  async function handleDelete(listing: MyListingItem) {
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

  async function handlePublish(listing: MyListingItem) {
    setRowError((prev) => ({ ...prev, [listing.id]: null }))
    setFormError(null)
    // The API refuses it too (Listing.CategoryRequired / ConditionRequired / PriceRequired); checked here
    // first so the seller sees at once everything that is missing.
    const missing = missingForPublish(listing)
    if (missing.length > 0) {
      setRowError((prev) => ({ ...prev, [listing.id]: t('myListings.completeBeforePublish', { fields: missing.join(', ') }) }))
      return
    }
    setPublishingId(listing.id)
    try {
      // "Renunță": the draft stays as it is. The old listing renewed: the list shows it Active again.
      const decision = await confirmPublish(listing.id)
      if (decision === 'cancel') return
      if (decision === 'publish') await api.post<void>(`/listings/${listing.id}/publish`)
      await reloadMine()
    } catch (err) {
      if (err instanceof ApiError) {
        const placed = placeListingError(err)
        const message =
          err.code === 'Listing.CategoryInactive'
            ? t('myListings.categoryInactivePublish')
            : (placed.form ?? Object.values(placed.fields).find(Boolean) ?? err.message)
        setRowError((prev) => ({ ...prev, [listing.id]: message }))
      } else {
        setFormError(translate('common.unexpectedError'))
      }
    } finally {
      setPublishingId(null)
    }
  }

  async function handleRenew(listing: MyListingItem) {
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
  async function handlePromote(listing: MyListingItem) {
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
  // Drafts first, all of them; then everything still live (active, reserved, expired, and hidden by an
  // Admin), with its status badge and pages; sold listings go in their own section at the bottom, dimmed,
  // with only Delete available — nothing to edit, promote or watch on them anymore.
  const drafts = all.filter((l) => l.status === 'Draft')
  const sold = all.filter((l) => l.status === 'Sold')
  const published = all.filter((l) => l.status !== 'Draft' && l.status !== 'Sold')
  const totalPages = Math.max(1, Math.ceil(published.length / PAGE_SIZE))
  const safePage = Math.min(page, totalPages)
  const visible = published.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE)

  function renderRow(listing: MyListingItem) {
    const isDraft = listing.status === 'Draft'
    const isSold = listing.status === 'Sold'
    const missing = isDraft ? missingForPublish(listing) : []
    const details: string[] = []
    if (listing.category !== null) details.push(labelOf(listing.category))
    if (listing.condition !== null) details.push(CONDITION_LABELS[listing.condition])
    const art = (
      <img
        className="listing-row__thumb listing-row__thumb--art"
        src={categoryIllustration(listing.category ?? '')}
        alt=""
        loading="lazy"
      />
    )
    const open = (event: MouseEvent<HTMLElement>) => {
      if ((event.target as HTMLElement).closest(OWN_CLICK)) return
      navigate(rowTarget(listing))
    }
    return (
      <article key={listing.id} className={`listing-row listing-row--link${isSold ? ' listing-row--sold' : ''}`} onClick={open}>
        {listing.coverPhotoUrl ? (
          <PhotoWithFallback className="listing-row__thumb" src={photoSrc(listing.coverPhotoUrl)} loading="lazy" fallback={art} />
        ) : (
          art
        )}
        <div>
          <h2 className="listing-row__title">
            <Link to={rowTarget(listing)} className="listing-row__title-link">
              {listing.title}
            </Link>
          </h2>
          <div className="listing-row__meta">
            <Badge tone={statusTone(listing.status)}>{LISTING_STATUS_LABELS[listing.status]}</Badge>
            {details.map((text) => (
              <span key={text}>{text}</span>
            ))}
            {listing.price !== null && <span className="listing-row__price">{formatRon(listing.price)}</span>}
            {missing.length > 0 && <span>{t('myListings.missingFields', { fields: missing.join(', ') })}</span>}
            {listing.status === 'Reserved' && listing.reservedPrice !== null && listing.reservedPrice !== listing.price && (
              <span>{t('myListings.reservedAt', { price: formatRon(listing.reservedPrice) })}</span>
            )}
            {listing.status === 'Reserved' && listing.reservedByName && (
              <span>
                {t('myListings.reservedByPrefix')}{' '}
                {listing.reservationConversationId ? (
                  <Link to={`/messages/${listing.reservationConversationId}`} className="listing-row__reserved-by">
                    {listing.reservedByName}
                  </Link>
                ) : (
                  <strong>{listing.reservedByName}</strong>
                )}
              </span>
            )}
            {listing.status === 'Active' && listing.expiresAt && <span>{expiryText(listing.expiresAt)}</span>}
            {isPromoted(listing.promotedUntil) && (
              <Badge tone="accent">
                {t('myListings.promotedUntil', {
                  date: formatDate(listing.promotedUntil!, { day: '2-digit', month: 'short' }),
                })}
              </Badge>
            )}
          </div>
        </div>
        <div className="listing-row__actions">
          {isDraft && (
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
          {listing.status === 'Reserved' && (
            <ConfirmSaleButton
              listingId={listing.id}
              title={listing.title}
              reservationId={listing.reservationId}
              size="sm"
              onConfirmed={reloadMine}
            />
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
          {!isDraft && !isSold && (
            <Button
              variant="secondary"
              size="sm"
              aria-expanded={statsId === listing.id}
              onClick={() => setStatsId(statsId === listing.id ? null : listing.id)}
            >
              {t('myListings.stats')}
            </Button>
          )}
          {!isSold && (
            <ButtonLink to={`/my/listings/${listing.id}/edit`} variant="secondary" size="sm">
              {t('myListings.edit')}
            </ButtonLink>
          )}
          <Button
            variant="danger"
            size="sm"
            disabled={deletingId === listing.id}
            loading={deletingId === listing.id}
            onClick={() => setConfirmingDelete(listing)}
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
    )
  }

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
        <>
          {drafts.length > 0 && (
            <section className="listings-section" aria-labelledby="my-listings-drafts">
              <h2 id="my-listings-drafts" className="listings-section__title">
                {t('myListings.draftsTitle', { count: drafts.length })}
              </h2>
              <div className="listings-list">{drafts.map(renderRow)}</div>
            </section>
          )}
          <section className="listings-section" aria-labelledby="my-listings-published">
            <h2 id="my-listings-published" className="listings-section__title">
              {t('myListings.publishedTitle', { count: published.length })}
            </h2>
            {published.length === 0 ? (
              <p className="field__hint">{t('myListings.publishedEmpty')}</p>
            ) : (
              <div className="listings-list">
                {visible.map(renderRow)}
                <div className="listings-page__footer">
                  <Pagination page={safePage} totalPages={totalPages} onChange={setPage} />
                </div>
              </div>
            )}
          </section>
          {sold.length > 0 && (
            <section className="listings-section" aria-labelledby="my-listings-sold">
              <h2 id="my-listings-sold" className="listings-section__title">
                {t('myListings.soldTitle', { count: sold.length })}
              </h2>
              <div className="listings-list">{sold.map(renderRow)}</div>
            </section>
          )}
        </>
      )}
      {dialog}
      {confirmingDelete && (
        <ConfirmDialog
          message={t('myListings.confirmDelete', { title: confirmingDelete.title })}
          confirmText={t('myListings.delete')}
          cancelText={t('confirmDialog.cancel')}
          tone="danger"
          onConfirm={() => {
            const listing = confirmingDelete
            setConfirmingDelete(null)
            void handleDelete(listing)
          }}
          onCancel={() => setConfirmingDelete(null)}
        />
      )}
    </div>
  )
}
