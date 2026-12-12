import { api } from '../../api/client'
import { Button, ButtonLink, Card } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { ConfirmSaleButton } from './ConfirmSaleButton'
import type { ListingDetail } from './types'

type Props = {
  listing: ListingDetail
  busy: string | null
  onPromote: () => void
  onSaleConfirmed: (listing: ListingDetail) => void
}

// Seller-only actions on a single listing: promote (Active), confirm the sale (Reserved) and edit.
// Promote opens Stripe Checkout, same flow as the "Promovează" button on /my/listings.
export function ListingSellerActions({ listing, busy, onPromote, onSaleConfirmed }: Props) {
  const t = useT()
  return (
    <Card className="listing-page__actions">
      <p>{t('listingPage.yours')}</p>
      <div className="listing-page__buttons">
        {listing.status === 'Active' && (
          <Button onClick={onPromote} loading={busy === 'promote'}>
            {busy === 'promote' ? t('myListings.promoting') : t('myListings.promote')}
          </Button>
        )}
        {listing.status === 'Reserved' && (
          <ConfirmSaleButton
            listingId={listing.id}
            title={listing.title}
            onConfirmed={async () => {
              onSaleConfirmed(await api.get<ListingDetail>(`/listings/${listing.id}`))
            }}
          />
        )}
        <ButtonLink to={`/my/listings/${listing.id}/edit`} variant="secondary">
          {t('listingPage.edit')}
        </ButtonLink>
      </div>
    </Card>
  )
}
