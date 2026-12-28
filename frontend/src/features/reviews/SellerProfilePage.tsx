import { useEffect, useState } from 'react'
import { useParams } from 'react-router'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Avatar, Card, EmptyState, Loading, Pagination, VerifiedBadge } from '../../app/ui'
import { BlockButton } from '../blocks/BlockButton'
import { ReportMemberButton } from '../member-reports/ReportMemberButton'
import { ListingGrid } from '../listings/ListingCard'
import { formatDate, type PublicProfile } from '../listings/publicTypes'
import '../listings/browse.css'
import './reviews.css'
import { useT } from '../../i18n/LanguageContext'

interface MemberReview {
  id: string
  listingId: string
  reviewerId: string
  rating: number
  comment: string | null
  createdAt: string
  reviewerName: string | null
  reviewerAvatarUrl: string | null
}

interface GetMemberReviewsResponse {
  memberId: string
  averageRating: number | null
  reviewCount: number
  items: MemberReview[]
  count: number
  page: number
  pageSize: number
}

const PAGE_SIZE = 10

// A seller's public page: name, rating, active listings and the reviews buyers left after a sale.
export function SellerProfilePage() {
  const { id = '' } = useParams()
  return <SellerProfile key={id} id={id} />
}

function SellerProfile({ id }: { id: string }) {
  const t = useT()
  const [profile, setProfile] = useState<PublicProfile | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  const [reviews, setReviews] = useState<GetMemberReviewsResponse | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<PublicProfile>(`/members/${id}/profile`, { signal: controller.signal, auth: false })
      .then(setProfile)
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
  }, [id])

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetMemberReviewsResponse>(`/members/${id}/reviews?page=${page}&pageSize=${PAGE_SIZE}`, { signal: controller.signal, auth: false })
      .then(setReviews)
      .catch(() => setReviews(null))
    return () => controller.abort()
  }, [id, page])

  if (error) return <Alert tone="error">{error}</Alert>
  if (!profile) return <Loading text={t('reviews.seller.loading')} />

  const totalPages = reviews ? Math.max(1, Math.ceil(reviews.reviewCount / PAGE_SIZE)) : 1

  return (
    <div className="seller">
      <header className="seller__head">
        <Avatar url={profile.avatarUrl} initials={profile.name.slice(0, 1).toUpperCase()} className="seller__avatar" />
        <div>
          <h1 className="seller__name">
            {profile.name}
            {profile.studentVerified && (
              <>
                {' '}
                <VerifiedBadge size="md" />
              </>
            )}
          </h1>
          <p className="seller__meta">
            {t('reviews.seller.memberSince', { date: formatDate(profile.memberSince) })}
            {' · '}
            {profile.averageRating === null ? (
              t('reviews.seller.noReviews')
            ) : (
              <Stars
                value={profile.averageRating}
                label={
                  profile.reviewCount === 1
                    ? t('reviews.seller.averageOne', { average: profile.averageRating.toFixed(1) })
                    : t('reviews.seller.average', { average: profile.averageRating.toFixed(1), count: profile.reviewCount })
                }
              />
            )}
          </p>
        </div>
        <div className="seller__actions">
          <BlockButton memberId={id} name={profile.name} />
          <ReportMemberButton memberId={id} name={profile.name} />
        </div>
      </header>

      <Card>
        <h2 className="seller__section-title">{t('reviews.seller.activeListings')}</h2>
        {profile.activeListings.length === 0 ? (
          <p className="seller__muted">{t('reviews.seller.noActive')}</p>
        ) : (
          <ListingGrid listings={profile.activeListings} />
        )}
      </Card>

      <Card>
        <h2 className="seller__section-title">{t('reviews.seller.reviews')}</h2>
        {reviews === null || reviews.reviewCount === 0 ? (
          <EmptyState title={t('reviews.seller.noneTitle')}>{t('reviews.seller.noneText')}</EmptyState>
        ) : (
          <>
            <ul className="seller__reviews">
              {reviews.items.map((r) => (
                <li key={r.id}>
                  {r.reviewerName && (
                    <div className="seller__reviewer">
                      <Avatar url={r.reviewerAvatarUrl} initials={r.reviewerName.slice(0, 1).toUpperCase()} className="seller__reviewer-avatar" />
                      <strong>{r.reviewerName}</strong>
                    </div>
                  )}
                  <div className="seller__review-top">
                    <Stars value={r.rating} label={t('reviews.seller.ratingOf5', { rating: r.rating })} />
                    <time>{formatDate(r.createdAt)}</time>
                  </div>
                  {r.comment && <p>{r.comment}</p>}
                </li>
              ))}
            </ul>
            <Pagination page={page} totalPages={totalPages} onChange={setPage} />
          </>
        )}
      </Card>
    </div>
  )
}

function Stars({ value, label }: { value: number; label: string }) {
  const full = Math.round(value)
  return (
    <span className="stars" title={label} aria-label={label}>
      {'★'.repeat(full)}
      <span className="stars__empty">{'★'.repeat(5 - full)}</span>
      <span className="stars__text">{label}</span>
    </span>
  )
}
