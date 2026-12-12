import { useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router'
import { useAuth } from '../../app/auth/AuthContext'
import { Alert, ButtonLink, Card, Loading } from '../../app/ui'
import { useLanguage, useT } from '../../i18n/LanguageContext'
import { PickupPointSection } from '../pickup-points/PickupPointSection'
import { ListingGrid } from './ListingCard'
import { ListingBuyerActions } from './ListingBuyerActions'
import { ListingGallery } from './ListingGallery'
import { ListingSellerActions } from './ListingSellerActions'
import { ListingSoldBuyerCard } from './ListingSoldBuyerCard'
import { ListingSummary } from './ListingSummary'
import { useCategories } from './categories'
import { useListingData } from './useListingData'
import { useListingPageActions } from './useListingPageActions'
import { useListingPageTranslation } from './useListingPageTranslation'
import './browse.css'

// One listing: photos, details, the seller, the actions of a buyer (favorite, reserve, write to the
// seller, report) or of the seller (photos, edit), and the similar listings.
export function ListingPage() {
  const { id = '' } = useParams()
  return <ListingView key={id} id={id} />
}

function ListingView({ id }: { id: string }) {
  const t = useT()
  const { language } = useLanguage()
  const { labelOf } = useCategories()
  const { user } = useAuth()
  const [searchParams] = useSearchParams()

  const { listing, setListing, loadError, photos, seller, similar, favorite, setFavorite, purchase, setPurchase, isSeller } =
    useListingData(id)
  const { translation, showTranslated, setShowTranslated, translating, translationError, translateToEnglish } =
    useListingPageTranslation(id, language)
  const actions = useListingPageActions({ id, favorite, setListing, setFavorite })

  const [current, setCurrent] = useState(0)

  if (loadError) {
    return (
      <div className="listing-page">
        <Alert tone="error">{loadError}</Alert>
        <ButtonLink to="/listings" variant="secondary">
          {t('listingPage.backToListings')}
        </ButtonLink>
      </div>
    )
  }
  if (!listing) return <Loading text={t('listingPage.loading')} />

  const translated = showTranslated && translation !== null
  const title = translated ? translation.title : listing.title
  const description = translated ? translation.description : listing.description
  const categoryLabel = listing.category ? labelOf(listing.category) : null
  const initialReviewing = searchParams.get('review') === '1'

  return (
    <div className="listing-page">
      <Link to="/listings" className="listing-page__back">
        {t('listingPage.all')}
      </Link>

      <div className="listing-page__top">
        <ListingGallery
          title={title}
          category={listing.category}
          categoryLabel={categoryLabel}
          photos={photos}
          current={current}
          onSelect={setCurrent}
        />

        <div className="listing-page__info">
          <ListingSummary
            listing={listing}
            title={title}
            categoryLabel={categoryLabel}
            seller={seller}
            translation={translation}
            translated={translated}
            translating={translating}
            translationError={translationError}
            notice={actions.notice}
            actionError={actions.actionError}
            shareBusy={actions.busy === 'share'}
            onShowOriginal={() => setShowTranslated(false)}
            onShowTranslation={() => setShowTranslated(true)}
            onTranslate={translateToEnglish}
            onShare={actions.share}
          />

          {!user && (
            <Card className="listing-page__actions">
              <p>{t('listingPage.loginPrompt')}</p>
              <ButtonLink to="/login">{t('layout.login')}</ButtonLink>
            </Card>
          )}

          {user && isSeller && (
            <ListingSellerActions
              listing={listing}
              busy={actions.busy}
              onPromote={actions.promote}
              onSaleConfirmed={(next) => {
                setListing(next)
                actions.setNotice(t('confirmSale.done'))
              }}
            />
          )}

          {/* A sold listing: nothing to save, reserve or offer. Its buyer sees the price paid and can review the seller. */}
          {user && !isSeller && listing.status === 'Sold' && purchase && (
            <ListingSoldBuyerCard
              listing={listing}
              purchase={purchase}
              initialReviewing={initialReviewing}
              onPurchaseChange={setPurchase}
              onReviewSent={() => actions.setNotice(t('listingPage.reviewSent'))}
            />
          )}

          {user && !isSeller && listing.status !== 'Sold' && (
            <ListingBuyerActions
              listing={listing}
              favorite={favorite}
              busy={actions.busy}
              offerError={actions.offerError}
              onReserve={actions.reserve}
              onToggleFavorite={actions.toggleFavorite}
              onMakeOffer={actions.makeOffer}
              onClearOfferError={actions.clearOfferError}
              onSendMessage={actions.sendMessage}
              onReport={actions.report}
            />
          )}
        </div>
      </div>

      {description && (
        <section className="listing-page__section">
          <h2 className="listing-page__section-title">{t('listingPage.description')}</h2>
          <p className="listing-page__description">{description}</p>
        </section>
      )}

      <PickupPointSection pickupPointId={listing.pickupPointId} customPickup={listing.customPickup} />

      {similar.length > 0 && (
        <section className="listing-page__section">
          <h2 className="listing-page__section-title">{t('listingPage.similar')}</h2>
          <ListingGrid listings={similar} />
        </section>
      )}
    </div>
  )
}
