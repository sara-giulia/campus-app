import { Link } from 'react-router'
import { Alert, Avatar, Badge, Button } from '../../app/ui'
import { useLanguage, useT } from '../../i18n/LanguageContext'
import { formatDate, formatPrice, type PublicProfile } from './publicTypes'
import { CONDITION_LABELS, LISTING_STATUS_LABELS, type ListingDetail, type ListingTranslation } from './types'

type Props = {
  listing: ListingDetail
  title: string
  categoryLabel: string | null
  seller: PublicProfile | null
  translation: ListingTranslation | null
  translated: boolean
  translating: boolean
  translationError: string | null
  notice: string | null
  actionError: string | null
  shareBusy: boolean
  onShowOriginal: () => void
  onShowTranslation: () => void
  onTranslate: () => void
  onShare: () => void
}

// The right-hand column of the listing page, above the action card: badges, the (translated)
// title and price, the translate control, the "published on" line, the seller chip, and the
// share button. Notices and action errors land here so the user sees them close to what they
// clicked.
export function ListingSummary({
  listing,
  title,
  categoryLabel,
  seller,
  translation,
  translated,
  translating,
  translationError,
  notice,
  actionError,
  shareBusy,
  onShowOriginal,
  onShowTranslation,
  onTranslate,
  onShare,
}: Props) {
  const t = useT()
  const { language } = useLanguage()
  return (
    <>
      <div className="listing-page__badges">
        {/* A draft (seen only by its seller) may still lack its category, condition or price. */}
        {categoryLabel && <Badge tone="accent">{categoryLabel}</Badge>}
        {listing.condition && <Badge>{CONDITION_LABELS[listing.condition]}</Badge>}
        {listing.status !== 'Active' && <Badge tone="warning">{LISTING_STATUS_LABELS[listing.status]}</Badge>}
      </div>
      <h1 className="listing-page__title">{title}</h1>
      {listing.price !== null && <p className="listing-page__price">{formatPrice(listing.price)}</p>}
      {!translation?.isOriginal && (
        <div className="listing-page__translate">
          {translated ? (
            <Button variant="ghost" size="sm" onClick={onShowOriginal}>
              {language === 'en' ? t('listingPage.showOriginalEn') : t('listingPage.showOriginal')}
            </Button>
          ) : language === 'en' ? (
            translation && (
              <Button variant="ghost" size="sm" onClick={onShowTranslation}>
                {t('listingPage.showTranslation')}
              </Button>
            )
          ) : (
            <Button variant="ghost" size="sm" onClick={onTranslate} loading={translating}>
              {t('listingPage.translate')}
            </Button>
          )}
          {translated && <small>{t('listingPage.translatedNote')}</small>}
        </div>
      )}
      {translationError && <Alert tone="error">{translationError}</Alert>}
      <p className="listing-page__date">{t('listingPage.publishedOn', { date: formatDate(listing.createdAt) })}</p>

      {seller && (
        <Link to={`/members/${seller.id}`} className="seller-chip">
          <Avatar url={seller.avatarUrl} initials={seller.name.slice(0, 1).toUpperCase()} className="seller-chip__avatar" />
          <span>
            <strong>{seller.name}</strong>
            <small>
              {seller.averageRating === null
                ? t('listingPage.noReviews')
                : seller.reviewCount === 1
                  ? t('listingPage.reviewsOne', { rating: seller.averageRating.toFixed(1) })
                  : t('listingPage.reviews', { rating: seller.averageRating.toFixed(1), count: seller.reviewCount })}
            </small>
          </span>
        </Link>
      )}

      {notice && <Alert tone="success">{notice}</Alert>}
      {actionError && <Alert tone="error">{actionError}</Alert>}

      <div className="listing-page__share">
        <Button variant="ghost" size="sm" onClick={onShare} loading={shareBusy}>
          {t('listingPage.share')}
        </Button>
      </div>
    </>
  )
}
