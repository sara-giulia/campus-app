import { Button, ButtonLink } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { ConfirmSaleButton } from './ConfirmSaleButton'
import { isPromoted, type MyListingItem } from './myListings'

// What is running on this row right now.
export type RowBusy = {
  publishing: boolean
  promoting: boolean
  renewing: boolean
  deleting: boolean
}

export type RowActions = {
  publish: (listing: MyListingItem) => Promise<void>
  promote: (listing: MyListingItem) => Promise<void>
  renew: (listing: MyListingItem) => Promise<void>
  askDelete: (listing: MyListingItem) => void
  toggleStats: (listingId: string) => void
  reload: () => Promise<void>
}

type Props = {
  listing: MyListingItem
  busy: RowBusy
  statsOpen: boolean
  actions: RowActions
}

type BusyButtonProps = {
  busy: boolean
  disabled: boolean
  label: string
  busyLabel: string
  variant?: 'secondary' | 'danger'
  onClick: () => void
}

// A small button that shows a spinner and another text while its action runs.
function BusyButton({ busy, disabled, label, busyLabel, variant, onClick }: BusyButtonProps) {
  return (
    <Button size="sm" variant={variant} disabled={disabled} loading={busy} onClick={onClick}>
      {busy ? busyLabel : label}
    </Button>
  )
}

// The buttons that depend on the status: publish a draft, promote, confirm a sale, renew.
function StatusAction({ listing, busy, actions }: Omit<Props, 'statsOpen'>) {
  const t = useT()
  const { publishing, promoting, renewing, deleting } = busy

  switch (listing.status) {
    case 'Draft':
      return (
        <BusyButton
          busy={publishing}
          disabled={publishing || deleting}
          label={t('myListings.publish')}
          busyLabel={t('myListings.publishing')}
          onClick={() => void actions.publish(listing)}
        />
      )
    case 'Active':
      if (isPromoted(listing.promotedUntil)) return null
      return (
        <BusyButton
          variant="secondary"
          busy={promoting}
          disabled={promoting || deleting}
          label={t('myListings.promote')}
          busyLabel={t('myListings.promoting')}
          onClick={() => void actions.promote(listing)}
        />
      )
    case 'Reserved':
      return (
        <ConfirmSaleButton
          listingId={listing.id}
          title={listing.title}
          reservationId={listing.reservationId}
          size="sm"
          onConfirmed={actions.reload}
        />
      )
    case 'Expired':
      return (
        <BusyButton
          busy={renewing}
          disabled={renewing || deleting}
          label={t('myListings.renew')}
          busyLabel={t('myListings.renewing')}
          onClick={() => void actions.renew(listing)}
        />
      )
    default:
      return null
  }
}

// The buttons of a row. A sold listing can only be deleted.
export function ListingRowActions({ listing, busy, statsOpen, actions }: Props) {
  const t = useT()
  const isSold = listing.status === 'Sold'
  const hasStats = listing.status !== 'Draft' && !isSold

  return (
    <div className="listing-row__actions">
      <StatusAction listing={listing} busy={busy} actions={actions} />
      {hasStats && (
        <Button variant="secondary" size="sm" aria-expanded={statsOpen} onClick={() => actions.toggleStats(listing.id)}>
          {t('myListings.stats')}
        </Button>
      )}
      {!isSold && (
        <ButtonLink to={`/my/listings/${listing.id}/edit`} variant="secondary" size="sm">
          {t('myListings.edit')}
        </ButtonLink>
      )}
      <BusyButton
        variant="danger"
        busy={busy.deleting}
        disabled={busy.deleting}
        label={t('myListings.delete')}
        busyLabel={t('myListings.deleting')}
        onClick={() => actions.askDelete(listing)}
      />
    </div>
  )
}
