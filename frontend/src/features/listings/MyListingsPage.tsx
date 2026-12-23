import { Alert, ButtonLink, ConfirmDialog, Loading, PageHeader } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { useCategories } from './categories'
import { ListingRow } from './ListingRow'
import type { RowActions } from './ListingRowActions'
import type { MyListingItem } from './myListings'
import { MyListingsSections } from './MyListingsSections'
import { PromotedBanner } from './PromotedBanner'
import { useMyListings } from './useMyListings'
import './listings.css'

export function MyListingsPage() {
  const t = useT()
  const { labelOf } = useCategories()
  const mine = useMyListings()
  const { items, loadError, confirmingDelete } = mine

  if (items === null && loadError === null) return <Loading text={t('myListings.loading')} />

  if (loadError) {
    return (
      <div className="listings-page">
        <PageHeader eyebrow={t('myListings.eyebrow')} title={t('myListings.title')} />
        <Alert tone="error">{loadError}</Alert>
      </div>
    )
  }

  const actions: RowActions = {
    publish: mine.handlePublish,
    promote: mine.handlePromote,
    renew: mine.handleRenew,
    askDelete: mine.setConfirmingDelete,
    toggleStats: mine.toggleStats,
    reload: mine.reload,
  }

  const renderRow = (listing: MyListingItem) => (
    <ListingRow
      key={listing.id}
      listing={listing}
      labelOf={labelOf}
      busy={{
        publishing: mine.publishingId === listing.id,
        promoting: mine.promotingId === listing.id,
        renewing: mine.renewingId === listing.id,
        deleting: mine.deletingId === listing.id,
      }}
      statsOpen={mine.statsId === listing.id}
      error={mine.rowError[listing.id]}
      actions={actions}
    />
  )

  return (
    <div className="listings-page">
      <PageHeader
        eyebrow={t('myListings.eyebrow')}
        title={t('myListings.title')}
        lead={t('myListings.lead')}
        actions={<ButtonLink to="/listings/new">{t('myListings.publishNew')}</ButtonLink>}
      />
      <PromotedBanner />
      {mine.formError && <Alert tone="error">{mine.formError}</Alert>}
      <MyListingsSections
        items={
          items ??
          /* v8 ignore next */
          []
        }
        page={mine.page}
        onPageChange={mine.setPage}
        renderRow={renderRow}
      />
      {mine.duplicateDialog}
      {confirmingDelete && (
        <ConfirmDialog
          message={t('myListings.confirmDelete', { title: confirmingDelete.title })}
          confirmText={t('myListings.delete')}
          cancelText={t('confirmDialog.cancel')}
          tone="danger"
          onConfirm={() => {
            mine.setConfirmingDelete(null)
            void mine.handleDelete(confirmingDelete)
          }}
          onCancel={() => mine.setConfirmingDelete(null)}
        />
      )}
    </div>
  )
}
