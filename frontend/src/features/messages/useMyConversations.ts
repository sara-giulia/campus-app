import { useEffect, useMemo, useState } from 'react'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { useLiveEvents } from '../live/LiveEventsContext'
import type { GetMyConversationsResponse, MyConversationItem } from './types'

// My conversations (as buyer and seller, newest first) plus an in-memory search filter.
// Bumped on a live message event so a new conversation or a new last message shows up at once,
// on a read event so a conversation read in another tab stops being marked, and when the stream
// opens again after a break so what was sent meanwhile shows up.
export function useMyConversations() {
  const [data, setData] = useState<GetMyConversationsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [search, setSearch] = useState('')
  const [version, setVersion] = useState(0)

  useLiveEvents((event) => {
    if (event.type === 'message' || event.type === 'read' || event.type === 'reconnected') setVersion((v) => v + 1)
  })

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetMyConversationsResponse>('/members/me/conversations', { signal: controller.signal })
      .then(setData)
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
  }, [version])

  const filtered = useMemo<MyConversationItem[]>(() => {
    if (!data) return []
    const q = search.trim().toLowerCase()
    if (!q) return data.items
    return data.items.filter(
      (c) =>
        c.otherMemberName.toLowerCase().includes(q) ||
        c.listingTitle.toLowerCase().includes(q),
    )
  }, [data, search])

  return { data, error, search, setSearch, filtered }
}
