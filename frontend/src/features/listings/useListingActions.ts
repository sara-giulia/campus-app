import { useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'
import { placeListingError } from './errors'
import { missingForPublish, type MyListingItem } from './myListings'
import { useDuplicateCheck } from './useDuplicateCheck'

type PromoteListingResponse = { sessionId: string; url: string }

type Options = {
  reload: () => Promise<void>
  setFormError: (message: string | null) => void
}

// What the seller does to one listing: delete, publish, renew, promote. The row shows the progress
// (the ...Id states) and the API's refusal (rowError); anything unexpected goes to the page's error.
export function useListingActions({ reload, setFormError }: Options) {
  const t = useT()
  const [deletingId, setDeletingId] = useState<string | null>(null)
  const [publishingId, setPublishingId] = useState<string | null>(null)
  const [renewingId, setRenewingId] = useState<string | null>(null)
  const [promotingId, setPromotingId] = useState<string | null>(null)
  const [rowError, setRowError] = useState<Record<string, string | null>>({})
  const { confirmPublish, dialog } = useDuplicateCheck()

  function showRowError(id: string, message: string | null) {
    setRowError((prev) => ({ ...prev, [id]: message }))
  }

  function clearErrors(id: string) {
    showRowError(id, null)
    setFormError(null)
  }

  function reportFailure(id: string, err: unknown, messageOf: (apiError: ApiError) => string) {
    if (err instanceof ApiError) showRowError(id, messageOf(err))
    else setFormError(translate('common.unexpectedError'))
  }

  // Runs after the seller confirmed in the dialog.
  async function handleDelete(listing: MyListingItem) {
    setDeletingId(listing.id)
    clearErrors(listing.id)
    try {
      await api.delete<void>(`/listings/${listing.id}`)
      await reload()
    } catch (err) {
      reportFailure(listing.id, err, (apiError) => placeListingError(apiError).form ?? apiError.message)
    } finally {
      setDeletingId(null)
    }
  }

  function publishMessage(err: ApiError): string {
    const placed = placeListingError(err)
    if (err.code === 'Listing.CategoryInactive') return t('myListings.categoryInactivePublish')
    return (
      placed.form ??
      Object.values(placed.fields).find(Boolean) ??
      /* v8 ignore next */
      err.message
    )
  }

  async function handlePublish(listing: MyListingItem) {
    clearErrors(listing.id)
    // The API refuses it too (Listing.CategoryRequired / ConditionRequired / PriceRequired); checked here
    // first so the seller sees at once everything that is missing.
    const missing = missingForPublish(listing)
    if (missing.length > 0) {
      showRowError(listing.id, t('myListings.completeBeforePublish', { fields: missing.join(', ') }))
      return
    }
    setPublishingId(listing.id)
    try {
      // "Renunță": the draft stays as it is. The old listing renewed: the list shows it Active again.
      const decision = await confirmPublish(listing.id)
      if (decision === 'cancel') return
      if (decision === 'publish') await api.post<void>(`/listings/${listing.id}/publish`)
      await reload()
    } catch (err) {
      reportFailure(listing.id, err, publishMessage)
    } finally {
      setPublishingId(null)
    }
  }

  function renewMessage(err: ApiError): string {
    if (err.code === 'Listing.CategoryInactive') return t('myListings.categoryInactiveRenew')
    return placeListingError(err).form ?? err.message
  }

  async function handleRenew(listing: MyListingItem) {
    setRenewingId(listing.id)
    clearErrors(listing.id)
    try {
      await api.post<void>(`/listings/${listing.id}/renew`)
      await reload()
    } catch (err) {
      reportFailure(listing.id, err, renewMessage)
    } finally {
      setRenewingId(null)
    }
  }

  function promoteMessage(err: ApiError): string {
    if (err.code === 'Payment.StripeNotConfigured') return t('myListings.promoteUnavailable')
    return placeListingError(err).form ?? err.message
  }

  // The backend creates a Stripe Checkout session and returns its hosted URL; we redirect the
  // browser to it, Stripe charges the card, then Stripe sends the user back to the SuccessUrl
  // configured on the API (which brings them back to this page with ?promoted=1).
  async function handlePromote(listing: MyListingItem) {
    setPromotingId(listing.id)
    clearErrors(listing.id)
    try {
      const response = await api.post<PromoteListingResponse>(`/listings/${listing.id}/promote`)
      window.location.href = response.url
    } catch (err) {
      reportFailure(listing.id, err, promoteMessage)
      setPromotingId(null)
    }
  }

  return {
    deletingId,
    publishingId,
    renewingId,
    promotingId,
    rowError,
    duplicateDialog: dialog,
    handleDelete,
    handlePublish,
    handleRenew,
    handlePromote,
  }
}
