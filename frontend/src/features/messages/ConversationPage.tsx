import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { useAuth } from '../../app/auth/AuthContext'
import { errorMessage } from '../../app/errorMessage'
import { Alert, Loading } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { offerErrorMessage } from '../offers/errors'
import '../offers/offers.css'
import { ConversationComposer } from './ConversationComposer'
import { ConversationHeader } from './ConversationHeader'
import { ConversationTimeline } from './ConversationTimeline'
import './messages.css'
import { useConversation } from './useConversation'

// Right pane of the two-pane messages layout: one conversation. All functionality (offers, block/report,
// suspicious warnings, live reloads) is kept — the page itself just wires the hook to the three parts.
export function ConversationPane({ id }: { id: string }) {
  const t = useT()
  const { user } = useAuth()
  const { conversation, loadError, reload } = useConversation(id)

  const [sending, setSending] = useState(false)
  const [sendError, setSendError] = useState<string | null>(null)
  const [offerBusy, setOfferBusy] = useState<{ offerId: string; action: string } | null>(null)
  const [offerError, setOfferError] = useState<string | null>(null)

  async function send(text: string) {
    setSending(true)
    setSendError(null)
    try {
      await api.post(`/conversations/${id}/messages`, { text })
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

  const otherName = user?.id === conversation.sellerId ? conversation.buyerName : conversation.sellerName
  const otherId = user?.id === conversation.sellerId ? conversation.buyerId : conversation.sellerId
  const otherAvatar = user?.id === conversation.sellerId ? conversation.buyerAvatarUrl : conversation.sellerAvatarUrl
  const isBuyer = user?.id === conversation.buyerId
  const hasPending = conversation.offers.some((o) => o.status === 'Pending')
  const listingActive = conversation.listingStatus === 'Active'
  // Why the buyer cannot make an offer right now, or null when they can.
  const offerBlocked = hasPending ? t('offers.chat.pendingReason') : !listingActive ? t('offers.chat.notActiveReason') : null

  return (
    <div className="chat">
      <ConversationHeader
        conversation={conversation}
        otherId={otherId}
        otherName={otherName}
        otherAvatar={otherAvatar}
      />

      <ConversationTimeline
        conversation={conversation}
        currentUserId={user?.id}
        otherName={otherName}
        otherAvatar={otherAvatar}
        offerBusy={offerBusy}
        onAnswer={(offerId, action) => quiet(answer(offerId, action))}
        onCounter={(offerId, amount) => answer(offerId, 'counter', { amount })}
      />

      <ConversationComposer
        isBuyer={isBuyer}
        offerBlocked={offerBlocked}
        sending={sending}
        sendError={sendError}
        offerError={offerError}
        onSend={send}
        onMakeOffer={makeOffer}
        onClearOfferError={() => setOfferError(null)}
      />
    </div>
  )
}
