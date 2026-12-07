import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { useAuth } from '../../app/auth/AuthContext'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Avatar, Button, Loading } from '../../app/ui'
import { BlockButton } from '../blocks/BlockButton'
import { ReportMemberButton } from '../member-reports/ReportMemberButton'
import { useLiveEvents } from '../live/LiveEventsContext'
import { formatDateTime } from '../listings/publicTypes'
import { useNotifications } from '../notifications/NotificationsContext'
import { OfferAmountForm } from '../offers/OfferAmountForm'
import { OfferBubble } from '../offers/OfferBubble'
import { offerErrorMessage } from '../offers/errors'
import type { Offer } from '../offers/types'
import '../offers/offers.css'
import { useUnreadMessages } from './UnreadMessagesContext'
import type { ConversationDetail, ConversationMessage } from './types'
import './messages.css'
import { useT } from '../../i18n/LanguageContext'

// New messages from the other member arrive on the live stream (features/live) and the page loads
// the conversation again at once. Only while the stream is not connected does it ask every few seconds.
const REFRESH_MS = 5000

type TimelineItem = { kind: 'message'; at: number; message: ConversationMessage } | { kind: 'offer'; at: number; offer: Offer }

// Messages and offers in one timeline, the oldest first. An offer made without a conversation starts it
// with a message at the same moment: on a tie the message comes first.
function timeline(conversation: ConversationDetail): TimelineItem[] {
  const items: TimelineItem[] = [
    ...conversation.messages.map((message) => ({ kind: 'message' as const, at: Date.parse(message.sentAt), message })),
    ...conversation.offers.map((offer) => ({ kind: 'offer' as const, at: Date.parse(offer.createdAt), offer })),
  ]
  return items.sort((a, b) => a.at - b.at || (a.kind === b.kind ? 0 : a.kind === 'message' ? -1 : 1))
}

// Right pane of the two-pane messages layout: one conversation. All functionality (offers, block/report,
// suspicious warnings, live reloads) stays the same — only the header no longer repeats a page title.
export function ConversationPane({ id }: { id: string }) {
  const t = useT()
  const { user } = useAuth()
  const { refresh: refreshUnread } = useUnreadMessages()
  const { setOpenConversationListing } = useNotifications()
  const [conversation, setConversation] = useState<ConversationDetail | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [text, setText] = useState('')
  const [sending, setSending] = useState(false)
  const [sendError, setSendError] = useState<string | null>(null)
  const [making, setMaking] = useState(false)
  const [offerBusy, setOfferBusy] = useState<{ offerId: string; action: string } | null>(null)
  const [offerError, setOfferError] = useState<string | null>(null)
  const endRef = useRef<HTMLDivElement>(null)
  const lastCount = useRef(0)

  // Bumped after sending and on a live event for this conversation, to load it again at once.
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

  // Scroll to the newest message or offer when one arrives.
  useEffect(() => {
    const count = (conversation?.messages.length ?? 0) + (conversation?.offers.length ?? 0)
    if (count !== lastCount.current) {
      lastCount.current = count
      endRef.current?.scrollIntoView({ block: 'end' })
    }
  }, [conversation])

  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSending(true)
    setSendError(null)
    try {
      await api.post(`/conversations/${id}/messages`, { text })
      setText('')
      reload()
    } catch (err) {
      setSendError(errorMessage(err))
    } finally {
      setSending(false)
    }
  }

  // Accept / reject / withdraw / counter on one offer; the conversation is loaded again after it.
  async function answer(offerId: string, action: string, body?: unknown) {
    setOfferBusy({ offerId, action })
    setOfferError(null)
    try {
      await api.post(`/offers/${offerId}/${action}`, body)
      reload()
    } catch (err) {
      setOfferError(offerErrorMessage(err))
      throw err
    } finally {
      setOfferBusy(null)
    }
  }

  // Errors are shown under the chat; the rejected promise only keeps the counter-offer form open.
  const quiet = (p: Promise<unknown>) => void p.catch(() => undefined)

  async function makeOffer(amount: number) {
    if (!conversation) return
    setOfferError(null)
    try {
      await api.post(`/listings/${conversation.listingId}/offers`, { amount })
      setMaking(false)
      reload()
    } catch (err) {
      setOfferError(offerErrorMessage(err))
      throw err
    }
  }

  if (loadError && !conversation) {
    return (
      <div className="chat">
        <Alert tone="error">{loadError}</Alert>
        <Link to="/messages">{t('messages.allMessages')}</Link>
      </div>
    )
  }
  if (!conversation) return <Loading text={t('messages.loadingConversation')} />

  const other = user?.id === conversation.sellerId ? conversation.buyerName : conversation.sellerName
  const otherId = user?.id === conversation.sellerId ? conversation.buyerId : conversation.sellerId
  const otherAvatar = user?.id === conversation.sellerId ? conversation.buyerAvatarUrl : conversation.sellerAvatarUrl
  const isBuyer = user?.id === conversation.buyerId
  const hasPending = conversation.offers.some((o) => o.status === 'Pending')
  const listingActive = conversation.listingStatus === 'Active'
  // Why the buyer cannot make an offer right now, or null when they can.
  const offerBlocked = hasPending ? t('offers.chat.pendingReason') : !listingActive ? t('offers.chat.notActiveReason') : null
  const priceLabel = conversation.listingPrice !== null ? `${conversation.listingPrice} lei` : null
  const headerLine = priceLabel ? `${conversation.listingTitle} - ${priceLabel}` : conversation.listingTitle

  return (
    <div className="chat">
      <div className="chat__head">
        <div className="chat__peer">
          <Avatar url={otherAvatar} initials={other.slice(0, 1).toUpperCase()} className="chat__avatar" />
          <div className="chat__peer-text">
            <h1 className="chat__title">{other}</h1>
            <span className="chat__listing">{headerLine}</span>
          </div>
        </div>
        <div className="chat__header-actions">
          <Link to={`/listings/${conversation.listingId}`} className="chat__view-listing">
            {t('messages.viewListing')}
          </Link>
          <div className="chat__actions">
            <BlockButton memberId={otherId} name={other} />
            <ReportMemberButton memberId={otherId} name={other} conversationId={conversation.id} />
          </div>
        </div>
      </div>

      <div className="chat__messages">
        {timeline(conversation).map((item) =>
          item.kind === 'message' ? (
            <div key={item.message.id} className={item.message.senderId === user?.id ? 'bubble bubble--mine' : 'bubble'}>
              {item.message.senderId !== user?.id && (
                <Avatar url={otherAvatar} initials={other.slice(0, 1).toUpperCase()} className="bubble__avatar" />
              )}
              <div className="bubble__content">
                {item.message.isSuspicious && (
                  <p className="bubble__warning" role="note">
                    {item.message.senderId === user?.id ? t('messages.suspiciousMine') : t('messages.suspicious')}
                  </p>
                )}
                <p>{item.message.text}</p>
                <time>{formatDateTime(item.message.sentAt)}</time>
              </div>
            </div>
          ) : (
            <OfferBubble
              key={item.offer.id}
              offer={item.offer}
              currentUserId={user?.id}
              listingPrice={conversation.listingPrice}
              busy={offerBusy?.offerId === item.offer.id ? offerBusy.action : null}
              onAccept={() => quiet(answer(item.offer.id, 'accept'))}
              onReject={() => quiet(answer(item.offer.id, 'reject'))}
              onWithdraw={() => quiet(answer(item.offer.id, 'withdraw'))}
              onCounter={(amount) => answer(item.offer.id, 'counter', { amount })}
            />
          ),
        )}
        <div ref={endRef} />
      </div>

      {offerError && <Alert tone="error">{offerError}</Alert>}

      {isBuyer && making && offerBlocked === null && (
        <OfferAmountForm
          label={t('offers.panel.howMuch')}
          submitText={t('offers.panel.submit')}
          onSubmit={makeOffer}
          onCancel={() => setMaking(false)}
        />
      )}

      <form className="chat__form" onSubmit={send}>
        {isBuyer && (
          <div className="chat__offer">
            <Button
              variant="secondary"
              disabled={offerBlocked !== null}
              aria-expanded={making}
              aria-describedby={offerBlocked !== null ? 'chat-offer-reason' : undefined}
              title={offerBlocked ?? undefined}
              onClick={() => {
                setMaking(!making)
                setOfferError(null)
              }}
            >
              {t('offers.panel.make')}
            </Button>
          </div>
        )}
        <textarea
          className="chat__input"
          placeholder={t('messages.placeholder')}
          maxLength={1000}
          value={text}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && !e.shiftKey) {
              e.preventDefault()
              e.currentTarget.form?.requestSubmit()
            }
          }}
        />
        <Button type="submit" loading={sending} disabled={text.trim() === ''}>
          {t('messages.send')}
        </Button>
      </form>
      {isBuyer && offerBlocked !== null && (
        <p id="chat-offer-reason" className="chat__offer-reason">
          {offerBlocked}
        </p>
      )}
      {sendError && <Alert tone="error">{sendError}</Alert>}
    </div>
  )
}
