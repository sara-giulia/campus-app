import { useState, type FormEvent } from 'react'
import { Alert, Button, Card } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { OfferAmountForm } from '../offers/OfferAmountForm'
import { formatPrice } from './publicTypes'
import type { ListingDetail } from './types'

type Props = {
  listing: ListingDetail
  favorite: boolean
  busy: string | null
  offerError: string | null
  onReserve: () => void
  onToggleFavorite: () => void
  onMakeOffer: (amount: number) => Promise<void>
  onClearOfferError: () => void
  onSendMessage: (text: string) => void
  onReport: (reason: string) => void
}

// Everything a signed-in, non-seller buyer sees on an Active or Reserved listing: reserve, make
// an offer, save/unsave, write to the seller, and report. The offer panel folds the price hint,
// the amount form and the inline error together so the parent only passes handlers.
export function ListingBuyerActions({
  listing,
  favorite,
  busy,
  offerError,
  onReserve,
  onToggleFavorite,
  onMakeOffer,
  onClearOfferError,
  onSendMessage,
  onReport,
}: Props) {
  const t = useT()
  const canBuy = listing.status === 'Active'
  const canWrite = listing.status === 'Active' || listing.status === 'Reserved'

  const [offering, setOffering] = useState(false)
  const [message, setMessage] = useState('')
  const [reportOpen, setReportOpen] = useState(false)
  const [reason, setReason] = useState('')

  const submitMessage = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    onSendMessage(message)
  }

  const submitReport = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    onReport(reason)
    setReason('')
    setReportOpen(false)
  }

  return (
    <Card className="listing-page__actions">
      <div className="listing-page__buttons">
        {canBuy && (
          <Button onClick={onReserve} loading={busy === 'reserve'}>
            {t('listingPage.reserve')}
          </Button>
        )}
        {canBuy && (
          <Button
            variant="secondary"
            aria-expanded={offering}
            onClick={() => {
              setOffering(!offering)
              onClearOfferError()
            }}
          >
            {t('offers.panel.make')}
          </Button>
        )}
        <Button variant="secondary" onClick={onToggleFavorite} loading={busy === 'favorite'}>
          {favorite ? t('listingPage.saved') : t('listingPage.save')}
        </Button>
      </div>

      {canBuy && offering && (
        <div className="listing-page__offer">
          {listing.price !== null && (
            <p className="field__hint">{t('listingPage.offerAskingPrice', { price: formatPrice(listing.price) })}</p>
          )}
          <OfferAmountForm
            label={t('offers.panel.howMuch')}
            submitText={t('offers.panel.submit')}
            onSubmit={onMakeOffer}
            onCancel={() => {
              setOffering(false)
              onClearOfferError()
            }}
          />
          {offerError && <Alert tone="error">{offerError}</Alert>}
        </div>
      )}

      {canWrite && (
        <form className="listing-page__message" onSubmit={submitMessage}>
          <label className="field__label" htmlFor="message">
            {t('listingPage.writeToSeller')}
          </label>
          <textarea
            id="message"
            className="listing-page__textarea"
            placeholder={t('listingPage.messagePlaceholder')}
            maxLength={1000}
            value={message}
            onChange={(e) => setMessage(e.target.value)}
          />
          <Button type="submit" variant="secondary" loading={busy === 'message'} disabled={message.trim() === ''}>
            {t('listingPage.sendMessage')}
          </Button>
        </form>
      )}

      {canWrite && !reportOpen && (
        <button type="button" className="listing-page__report-link" onClick={() => setReportOpen(true)}>
          {t('listingPage.report')}
        </button>
      )}
      {reportOpen && (
        <form className="listing-page__message" onSubmit={submitReport}>
          <label className="field__label" htmlFor="reason">
            {t('listingPage.reportWhy')}
          </label>
          <textarea id="reason" className="listing-page__textarea" maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
          <div className="listing-page__buttons">
            <Button type="submit" variant="danger" size="sm" loading={busy === 'report'} disabled={reason.trim() === ''}>
              {t('listingPage.sendReport')}
            </Button>
            <Button variant="ghost" size="sm" onClick={() => setReportOpen(false)}>
              {t('listingPage.cancelReport')}
            </Button>
          </div>
        </form>
      )}
    </Card>
  )
}
