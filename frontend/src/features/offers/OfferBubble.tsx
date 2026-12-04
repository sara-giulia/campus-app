import { useState } from 'react'
import { Button } from '../../app/ui'
import { formatRon } from '../../i18n/format'
import { useT } from '../../i18n/LanguageContext'
import { formatDateTime } from '../listings/publicTypes'
import { OfferAmountForm } from './OfferAmountForm'
import { OFFER_STATUS_LABELS, type Offer } from './types'

interface Props {
  offer: Offer
  currentUserId: string | undefined
  // The listing's asking price now, shown struck through next to the offered price (null on a draft).
  listingPrice: number | null
  // The action running on this offer, if any ('accept' | 'reject' | 'withdraw' | 'counter').
  busy: string | null
  onAccept: () => void
  onReject: () => void
  onWithdraw: () => void
  onCounter: (amount: number) => Promise<void>
}

// One offer in the chat, in its place among the messages, on the side of the member who made it:
// the offered price, the asking price struck through, the status. Only the pending offer has buttons:
// Acceptă / Refuză / Contraofertă for the member who has to answer it, Retrage for the buyer who made it.
// A rejected, countered or withdrawn offer is one short line with its price struck through.
export function OfferBubble({ offer, currentUserId, listingPrice, busy, onAccept, onReject, onWithdraw, onCounter }: Props) {
  const t = useT()
  const [countering, setCountering] = useState(false)

  const mine = offer.proposedById === currentUserId
  const pending = offer.status === 'Pending'
  const closed = offer.status === 'Rejected' || offer.status === 'Countered' || offer.status === 'Withdrawn'
  const canAnswer = pending && !mine && (currentUserId === offer.buyerId || currentUserId === offer.sellerId)
  const canWithdraw = pending && mine && currentUserId === offer.buyerId
  const kind = offer.parentOfferId ? t('offers.card.counter') : t('offers.card.offer')
  const showAsking = listingPrice !== null && listingPrice !== offer.amount

  const classes = ['offer-bubble', mine && 'offer-bubble--mine', `offer-bubble--${offer.status.toLowerCase()}`]
    .filter(Boolean)
    .join(' ')

  return (
    <div className={classes}>
      <div className="offer-bubble__line">
        <span className="offer-bubble__kind">{kind}</span>
        {closed ? (
          <s className="offer-bubble__amount">{formatRon(offer.amount)}</s>
        ) : (
          <strong className="offer-bubble__amount">{formatRon(offer.amount)}</strong>
        )}
        {!closed && showAsking && (
          <s className="offer-bubble__asking" title={t('offers.bubble.askingPrice', { price: formatRon(listingPrice) })}>
            {formatRon(listingPrice)}
          </s>
        )}
        <span className="offer-bubble__status">{OFFER_STATUS_LABELS[offer.status]}</span>
        {closed && <time className="offer-bubble__time">{formatDateTime(offer.createdAt)}</time>}
      </div>
      {!closed && <time className="offer-bubble__time">{formatDateTime(offer.createdAt)}</time>}

      {canAnswer && !countering && (
        <div className="offer-bubble__actions">
          <Button size="sm" loading={busy === 'accept'} disabled={busy !== null} onClick={onAccept}>
            {t('offers.card.accept')}
          </Button>
          <Button size="sm" variant="danger" loading={busy === 'reject'} disabled={busy !== null} onClick={onReject}>
            {t('offers.card.reject')}
          </Button>
          <Button size="sm" variant="secondary" disabled={busy !== null} onClick={() => setCountering(true)}>
            {t('offers.card.counter')}
          </Button>
        </div>
      )}
      {canAnswer && countering && (
        <OfferAmountForm
          label={t('offers.card.counterLabel')}
          submitText={t('offers.card.counterSubmit')}
          onSubmit={async (amount) => {
            await onCounter(amount)
            setCountering(false)
          }}
          onCancel={() => setCountering(false)}
        />
      )}
      {canWithdraw && (
        <div className="offer-bubble__actions">
          <Button size="sm" variant="ghost" loading={busy === 'withdraw'} disabled={busy !== null} onClick={onWithdraw}>
            {t('offers.card.withdraw')}
          </Button>
        </div>
      )}
    </div>
  )
}
