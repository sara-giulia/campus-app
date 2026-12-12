import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { useLiveEvents } from '../live/LiveEventsContext'
import { useNotifications } from '../notifications/NotificationsContext'
import { useUnreadMessages } from './UnreadMessagesContext'
import type { ConversationDetail } from './types'

// New messages from the other member arrive on the live stream (features/live) and the page loads
// the conversation again at once. Only while the stream is not connected does it ask every few seconds.
const REFRESH_MS = 5000

// Loads one conversation and keeps it fresh: a live event or a reload bump refetches it at once,
// a 5 s poll is used only when the live stream is not connected. The first load and every refresh
// mark the open conversation as read and refresh the unread badge; a 4xx on /read is swallowed so
// the chat keeps working — the next load will retry. Returns the conversation, any load error and
// a reload trigger the page bumps after sending or acting on an offer.
export function useConversation(id: string) {
  const { refresh: refreshUnread } = useUnreadMessages()
  const { setOpenConversationListing } = useNotifications()

  const [conversation, setConversation] = useState<ConversationDetail | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [version, setVersion] = useState(0)
  const reload = () => setVersion((v) => v + 1)

  // A notification may be about an offer in this conversation (new offer, counter-offer, answer):
  // loading it again is cheap, so any notification refreshes the page too.
  const live = useLiveEvents((event) => {
    if ((event.type === 'message' && event.conversationId === id) || event.type === 'notification') setVersion((v) => v + 1)
  })

  // The offers of this conversation are on the screen: their notifications raise no badge while it is open.
  const listingId = conversation?.listingId ?? null
  useEffect(() => {
    setOpenConversationListing(listingId)
    return () => setOpenConversationListing(null)
  }, [listingId, setOpenConversationListing])

  useEffect(() => {
    const controller = new AbortController()
    // Returns nothing: errors are handled inside, so the interval and the first call can just fire it.
    const fetchConversation = () => {
      api
        .get<ConversationDetail>(`/conversations/${id}`, { signal: controller.signal })
        .then((result) => {
          setConversation(result)
          setLoadError(null)
          // Open on the screen means read: on the first load and on every new message while it is open.
          if (result.unreadCount > 0) {
            api
              .post(`/conversations/${id}/read`, undefined, { signal: controller.signal })
              .then(refreshUnread)
              .catch(() => {
                // Not marked this time; the next load tries again.
              })
          }
        })
        .catch((err: unknown) => {
          if (!isAbort(err)) setLoadError(errorMessage(err))
        })
    }
    fetchConversation()
    const timer = live ? undefined : window.setInterval(fetchConversation, REFRESH_MS)
    return () => {
      window.clearInterval(timer)
      controller.abort()
    }
  }, [id, version, live, refreshUnread])

  return { conversation, loadError, reload }
}
