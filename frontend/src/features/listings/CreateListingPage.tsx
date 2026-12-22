import { useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { Card, PageHeader } from '../../app/ui'
import { placeListingError } from './errors'
import { ListingForm, type ListingFormAction, type ListingFormIntent, type ListingFormSubmitResult, type ListingFormValues } from './ListingForm'
import { syncPhotos, type PhotoEntry } from './photoEntries'
import type { CreateListingResponse } from './types'
import { useDuplicateCheck } from './useDuplicateCheck'
import './listings.css'
import { useT } from '../../i18n/LanguageContext'

// POST /api/v1/listings creates a draft (only Title is required; Category, Condition and Price are required
// when publishing; the seller comes from the JWT). "Salvează ca ciornă" checks only the title and then goes to
// "My listings"; "Publică" checks everything. Then the draft is synced with the form (removed photos deleted, missing ones uploaded one by one,
// order sent) and only when all of that worked, "Publică" publishes the draft.
// If a step fails, the id of the draft is kept: the next try updates that same draft, uploads only the
// photos that are not up yet and goes on. A second listing is never created.
// Before publishing, the seller is warned about almost identical listings of theirs (useDuplicateCheck):
// "Renunță" keeps the draft and stays here, renewing the old listing goes to "My listings".

const ACTIONS: ListingFormAction[] = [
  { intent: 'save', label: 'listings.action.saveDraft', submittingLabel: 'listings.action.saving', requires: 'title' },
  { intent: 'publish', label: 'listings.action.publish', submittingLabel: 'listings.action.publishing', requires: 'all' },
]

export function CreateListingPage() {
  const t = useT()
  const navigate = useNavigate()
  const [photos, setPhotos] = useState<PhotoEntry[]>([])
  const draftId = useRef<string | null>(null)
  // The photos the draft has on the server, in its order.
  const serverIds = useRef<string[]>([])
  const { confirmPublish, dialog } = useDuplicateCheck()

  async function handleSubmit(values: ListingFormValues, intent: ListingFormIntent): Promise<ListingFormSubmitResult> {
    try {
      if (draftId.current === null) {
        const created = await api.post<CreateListingResponse>('/listings', values)
        draftId.current = created.id
      } else {
        await api.put<void>(`/listings/${draftId.current}`, values)
      }
      const listingId = draftId.current

      const uploadError = await syncPhotos(listingId, photos, serverIds, setPhotos)
      if (uploadError) {
        return {
          ok: false,
          formError: t('listings.create.savedButUpload', { error: uploadError }),
        }
      }

      if (intent === 'publish') {
        const decision = await confirmPublish(listingId)
        if (decision === 'cancel') return { ok: false, formError: t('listings.duplicate.keptDraft') }
        if (decision === 'renewed') {
          navigate('/my/listings')
          return { ok: true }
        }
        try {
          await api.post<void>(`/listings/${listingId}/publish`)
        } catch (publishError) {
          if (publishError instanceof ApiError) {
            // E.g. Listing.CategoryInactive: the category was deactivated meanwhile.
            const placed = placeListingError(publishError)
            return {
              ok: false,
              fieldErrors: placed.fields,
              formError: t('listings.create.publishFailedWith', {
                reason:
                  placed.form ??
                  placed.fields.category ??
                  /* v8 ignore next */
                  publishError.message,
              }),
            }
          }
          return { ok: false, formError: t('listings.create.publishFailed') }
        }
      }

      navigate('/my/listings')
      return { ok: true }
    } catch (err) {
      if (err instanceof ApiError) {
        const placed = placeListingError(err)
        return { ok: false, fieldErrors: placed.fields, formError: placed.form }
      }
      return { ok: false, formError: t('common.unexpectedError') }
    }
  }

  return (
    <div className="listings-page">
      <PageHeader eyebrow={t('listings.browse.eyebrow')} title={t('listings.create.title')} lead={t('listings.create.lead')} />

      <Card className="listings-card">
        <ListingForm onSubmit={handleSubmit} actions={ACTIONS} photos={photos} onPhotosChange={setPhotos} showSuggestions />
      </Card>
      {dialog}
    </div>
  )
}
