import { useState, type FormEvent } from 'react'
import { Alert, Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { OfferAmountForm } from '../offers/OfferAmountForm'

type Props = {
  isBuyer: boolean
  offerBlocked: string | null
  sending: boolean
  sendError: string | null
  offerError: string | null
  onSend: (text: string) => Promise<void>
  onMakeOffer: (amount: number) => Promise<void>
  onClearOfferError: () => void
}

// The chat's input area: for a buyer, a toggle that reveals the OfferAmountForm (disabled with a
// tooltip when a pending offer or an inactive listing blocks a new one), and the textarea form.
// Enter sends, Shift+Enter inserts a newline. The parent keeps the send/offer side effects.
export function ConversationComposer({
  isBuyer,
  offerBlocked,
  sending,
  sendError,
  offerError,
  onSend,
  onMakeOffer,
  onClearOfferError,
}: Props) {
  const t = useT()
  const [text, setText] = useState('')
  const [making, setMaking] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    await onSend(text)
    setText('')
  }

  async function submitOffer(amount: number) {
    await onMakeOffer(amount)
    setMaking(false)
  }

  return (
    <>
      {offerError && <Alert tone="error">{offerError}</Alert>}

      {isBuyer && making && offerBlocked === null && (
        <OfferAmountForm
          label={t('offers.panel.howMuch')}
          submitText={t('offers.panel.submit')}
          onSubmit={submitOffer}
          onCancel={() => setMaking(false)}
        />
      )}

      <form className="chat__form" onSubmit={submit}>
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
                onClearOfferError()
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
    </>
  )
}
