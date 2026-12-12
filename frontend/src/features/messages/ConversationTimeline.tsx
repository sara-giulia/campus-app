import { useEffect, useRef } from 'react'
import { Avatar } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { formatDateTime } from '../listings/publicTypes'
import { OfferBubble } from '../offers/OfferBubble'
import type { Offer } from '../offers/types'
import type { ConversationDetail, ConversationMessage } from './types'

type TimelineItem =
  | { kind: 'message'; at: number; message: ConversationMessage }
  | { kind: 'offer'; at: number; offer: Offer }

// Messages and offers in one timeline, the oldest first. An offer made without a conversation starts
// it with a message at the same moment: on a tie the message comes first.
function timeline(conversation: ConversationDetail): TimelineItem[] {
  const items: TimelineItem[] = [
    ...conversation.messages.map((message) => ({ kind: 'message' as const, at: Date.parse(message.sentAt), message })),
    ...conversation.offers.map((offer) => ({ kind: 'offer' as const, at: Date.parse(offer.createdAt), offer })),
  ]
  return items.sort((a, b) => a.at - b.at || (a.kind === b.kind ? 0 : a.kind === 'message' ? -1 : 1))
}

type Props = {
  conversation: ConversationDetail
  currentUserId: string | undefined
  otherName: string
  otherAvatar: string | null
  offerBusy: { offerId: string; action: string } | null
  onAnswer: (offerId: string, action: 'accept' | 'reject' | 'withdraw') => void
  onCounter: (offerId: string, amount: number) => Promise<void>
}

// The scrollable chat timeline: text bubbles (with the "suspicious" note when the API flagged them)
// and OfferBubble cards. Scrolls to the newest item whenever the message or offer count changes.
export function ConversationTimeline({
  conversation,
  currentUserId,
  otherName,
  otherAvatar,
  offerBusy,
  onAnswer,
  onCounter,
}: Props) {
  const t = useT()
  const endRef = useRef<HTMLDivElement>(null)
  const lastCount = useRef(0)

  // Scroll to the newest message or offer when one arrives.
  useEffect(() => {
    const count = conversation.messages.length + conversation.offers.length
    if (count !== lastCount.current) {
      lastCount.current = count
      endRef.current?.scrollIntoView({ block: 'end' })
    }
  }, [conversation])

  return (
    <div className="chat__messages">
      {timeline(conversation).map((item) =>
        item.kind === 'message' ? (
          <div key={item.message.id} className={item.message.senderId === currentUserId ? 'bubble bubble--mine' : 'bubble'}>
            {item.message.senderId !== currentUserId && (
              <Avatar url={otherAvatar} initials={otherName.slice(0, 1).toUpperCase()} className="bubble__avatar" />
            )}
            <div className="bubble__content">
              {item.message.isSuspicious && (
                <p className="bubble__warning" role="note">
                  {item.message.senderId === currentUserId ? t('messages.suspiciousMine') : t('messages.suspicious')}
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
            currentUserId={currentUserId}
            listingPrice={conversation.listingPrice}
            busy={offerBusy?.offerId === item.offer.id ? offerBusy.action : null}
            onAccept={() => onAnswer(item.offer.id, 'accept')}
            onReject={() => onAnswer(item.offer.id, 'reject')}
            onWithdraw={() => onAnswer(item.offer.id, 'withdraw')}
            onCounter={(amount) => onCounter(item.offer.id, amount)}
          />
        ),
      )}
      <div ref={endRef} />
    </div>
  )
}
