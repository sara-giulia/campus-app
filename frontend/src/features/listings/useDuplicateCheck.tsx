import { useState, type ReactNode } from 'react'
import { api } from '../../api/client'
import { DuplicateWarningDialog, type PublishDecision } from './DuplicateWarningDialog'
import type { DuplicateListingItem, GetListingDuplicatesResponse } from './types'

interface PendingWarning {
  items: DuplicateListingItem[]
  resolve: (decision: PublishDecision) => void
}

// Asked right before POST /listings/{id}/publish (the create, edit and "My listings" pages):
// GET /listings/{id}/duplicates. Nothing close, the check off (checked: false) or failed: 'publish' at
// once, the warning must never stop a publish. Otherwise the dialog is shown and the promise waits for
// the seller's choice. The page renders `dialog` somewhere in its tree.
export function useDuplicateCheck(): {
  confirmPublish: (listingId: string) => Promise<PublishDecision>
  dialog: ReactNode
} {
  const [pending, setPending] = useState<PendingWarning | null>(null)

  async function confirmPublish(listingId: string): Promise<PublishDecision> {
    let found: GetListingDuplicatesResponse
    try {
      found = await api.get<GetListingDuplicatesResponse>(`/listings/${listingId}/duplicates`)
    } catch {
      return 'publish'
    }
    if (!found.checked || found.items.length === 0) return 'publish'

    return new Promise<PublishDecision>((resolve) => {
      setPending({ items: found.items, resolve })
    })
  }

  function decide(decision: PublishDecision) {
    pending?.resolve(decision)
    setPending(null)
  }

  const dialog = pending ? <DuplicateWarningDialog items={pending.items} onDecide={decide} /> : null

  return { confirmPublish, dialog }
}
