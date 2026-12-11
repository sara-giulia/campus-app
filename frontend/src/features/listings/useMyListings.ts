import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { useAuth } from '../../app/auth/AuthContext'
import { translate } from '../../i18n/store'
import type { MyListingItem, MyListingsResponse } from './myListings'
import { useListingActions } from './useListingActions'

function loadMessage(err: unknown): string {
  if (!(err instanceof ApiError)) return translate('common.unexpectedError')
  return err.code === 'Network.Unreachable' ? translate('common.networkUnreachable') : err.message
}

// The state of "My listings": the listings themselves, what the seller changes on them
// (useListingActions) and what is selected on the page.
export function useMyListings() {
  const { user } = useAuth()
  const [items, setItems] = useState<MyListingItem[] | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [formError, setFormError] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  // The listing whose delete waits for the in-app confirmation, if any.
  const [confirmingDelete, setConfirmingDelete] = useState<MyListingItem | null>(null)
  const [statsId, setStatsId] = useState<string | null>(null)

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
        setLoadError(loadMessage(err))
      })
    return () => controller.abort()
  }, [user])

  async function reload() {
    if (!user) return
    try {
      const data = await api.get<MyListingsResponse>('/members/me/listings')
      setItems(data.items)
    } catch (err) {
      setFormError(loadMessage(err))
    }
  }

  const actions = useListingActions({ reload, setFormError })

  function toggleStats(id: string) {
    setStatsId(statsId === id ? null : id)
  }

  return {
    ...actions,
    items,
    loadError,
    formError,
    reload,
    page,
    setPage,
    statsId,
    toggleStats,
    confirmingDelete,
    setConfirmingDelete,
  }
}
