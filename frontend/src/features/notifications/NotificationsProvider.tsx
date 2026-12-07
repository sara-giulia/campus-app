import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { useLocation } from 'react-router'
import { api } from '../../api/client'
import { useAuth } from '../../app/auth/AuthContext'
import { isAbort } from '../../app/errorMessage'
import { useLiveEvents } from '../live/LiveEventsContext'
import { NotificationsContext, type NotificationsState } from './NotificationsContext'
import type { GetMyNotificationsResponse, NotificationItem } from './types'

// Keep the badge quiet: never refetch faster than this, no matter how many route changes happen.
// A new notification does not wait for it: the live stream (features/live) tells us at once.
const REFRESH_THROTTLE_MS = 60_000

// The notifications that belong to a conversation: the price offers made, countered and answered in it.
const CONVERSATION_TYPES = new Set<NotificationItem['type']>(['OfferReceived', 'OfferCountered', 'OfferAccepted', 'OfferRejected'])

// Fetches the unread count only, by asking for the smallest page the API allows.
// Shared between the Layout badge and the NotificationsPage so one place keeps the number in sync.
export function NotificationsProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  const location = useLocation()
  const [unreadCount, setUnreadCount] = useState<number | null>(null)
  const lastFetchAtRef = useRef<number>(0)
  const controllerRef = useRef<AbortController | null>(null)
  const openListingRef = useRef<string | null>(null)

  const doFetch = useCallback(() => {
    // Nothing to ask for when nobody is logged in. The badge reads a null count as "not logged in"
    // through the memoised value below, so we only cancel in-flight work here and return.
    if (!user) {
      controllerRef.current?.abort()
      return
    }

    // Cancel any in-flight call: a route change during a slow request must not overwrite a fresher one.
    controllerRef.current?.abort()
    const controller = new AbortController()
    controllerRef.current = controller
    lastFetchAtRef.current = Date.now()

    api
      .get<GetMyNotificationsResponse>('/members/me/notifications?page=1&pageSize=1', { signal: controller.signal })
      .then((data) => {
        setUnreadCount(data.unreadCount)
      })
      .catch((err: unknown) => {
        if (isAbort(err)) return
        // Leave the previous number in place on a transient error; the badge never has to be exact.
      })
  }, [user])

  const refresh = useCallback(() => {
    // "refresh" is the explicit call from the page (after marking read); skip the throttle.
    lastFetchAtRef.current = 0
    doFetch()
  }, [doFetch])

  // On login/logout and on every navigation, but no faster than once per REFRESH_THROTTLE_MS.
  useEffect(() => {
    if (!user) return
    const elapsed = Date.now() - lastFetchAtRef.current
    if (elapsed >= REFRESH_THROTTLE_MS || lastFetchAtRef.current === 0) {
      doFetch()
    }
  }, [user, location.pathname, doFetch])

  const setOpenConversationListing = useCallback((listingId: string | null) => {
    openListingRef.current = listingId
  }, [])

  // While a conversation is open, the offer notifications about its listing are already on the screen:
  // they are marked read first, so the badge only counts the others.
  const markOpenConversationRead = useCallback(async (listingId: string) => {
    try {
      const unread = await api.get<GetMyNotificationsResponse>('/members/me/notifications?unreadOnly=true&page=1&pageSize=20')
      const seen = unread.items.filter((n) => n.listingId === listingId && CONVERSATION_TYPES.has(n.type))
      await Promise.all(seen.map((n) => api.post<void>(`/members/me/notifications/${n.id}/read`)))
    } catch {
      // Not marked this time: the badge simply counts them.
    }
  }, [])

  // A new notification arrived on the live stream, or the stream opened again and may have missed
  // some: load the count now, without the throttle.
  useLiveEvents((event) => {
    if (event.type !== 'notification' && event.type !== 'reconnected') return
    const listingId = openListingRef.current
    if (listingId === null) refresh()
    else void markOpenConversationRead(listingId).then(refresh)
  })

  // Cancel on unmount.
  useEffect(() => () => controllerRef.current?.abort(), [])

  // When nobody is logged in the internal state is stale; expose null so the badge stays hidden.
  const value = useMemo<NotificationsState>(
    () => ({ unreadCount: user ? unreadCount : null, refresh, setOpenConversationListing }),
    [user, unreadCount, refresh, setOpenConversationListing],
  )

  return <NotificationsContext.Provider value={value}>{children}</NotificationsContext.Provider>
}
