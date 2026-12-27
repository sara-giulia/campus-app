import { useCallback, useEffect, useRef, useState } from 'react'
import { useLanguage, useT } from '../../i18n/LanguageContext'
import { ApiError } from '../../api/errors'
import { askHelp } from './helpApi'
import { clearMessages, loadMessages, saveMessages } from './helpStorage'
import type { HelpAskHistoryTurn, HelpChatMessage } from './types'
import { ListingCard } from '../listings/ListingCard'
import './help.css'

// Floating chat bubble bottom-right + expandable panel. Conversation history is kept in
// localStorage (ephemeral — one browser, no server thread). The bubble is global, mounted
// once from Layout, so the chat stays alive while the user navigates between pages.
export function HelpChatWidget() {
  const t = useT()
  const { language } = useLanguage()
  const [open, setOpen] = useState(false)
  const [messages, setMessages] = useState<HelpChatMessage[]>(() => loadMessages())
  const [draft, setDraft] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const scrollerRef = useRef<HTMLDivElement>(null)
  const inputRef = useRef<HTMLTextAreaElement>(null)

  useEffect(() => {
    saveMessages(messages)
  }, [messages])

  /* c8 ignore start */
  useEffect(() => {
    if (!open) return
    const scroller = scrollerRef.current
    if (scroller) scroller.scrollTop = scroller.scrollHeight
    inputRef.current?.focus()
  }, [open, messages, pending])
  /* c8 ignore stop */

  const send = useCallback(async () => {
    const trimmed = draft.trim()
    /* c8 ignore next */
    if (!trimmed || pending) return

    const userMessage: HelpChatMessage = { id: crypto.randomUUID(), role: 'user', text: trimmed }
    const nextMessages = [...messages, userMessage]
    setMessages(nextMessages)
    setDraft('')
    setPending(true)
    setError(null)

    const history: HelpAskHistoryTurn[] = messages.map((m) => ({
      role: m.role === 'user' ? 'User' : 'Assistant',
      text: m.text,
    }))

    try {
      const answer = await askHelp({ message: trimmed, history, lang: language })
      setMessages((prev) => [
        ...prev,
        {
          id: crypto.randomUUID(),
          role: 'assistant',
          text: answer.text,
          listings: answer.listings?.length ? answer.listings : undefined,
        },
      ])
    } catch (err) {
      const message =
        err instanceof ApiError && err.status === 429
          ? t('help.rateLimited')
          : err instanceof ApiError && err.status === 503
            ? t('help.unavailable')
            : t('help.error')
      setError(message)
    } finally {
      setPending(false)
    }
  }, [draft, pending, messages, language, t])

  const reset = useCallback(() => {
    setMessages([])
    setError(null)
    clearMessages()
  }, [])

  return (
    <div className="help-widget">
      {open && (
        <section className="help-panel" aria-label={t('help.title')}>
          <header className="help-panel__header">
            <div>
              <h2 className="help-panel__title">{t('help.title')}</h2>
              <p className="help-panel__subtitle">{t('help.subtitle')}</p>
            </div>
            <div className="help-panel__actions">
              {messages.length > 0 && (
                <button type="button" className="help-panel__clear" onClick={reset}>
                  {t('help.clear')}
                </button>
              )}
              <button type="button" className="help-panel__close" onClick={() => setOpen(false)} aria-label={t('help.close')}>
                x
              </button>
            </div>
          </header>

          <div ref={scrollerRef} className="help-panel__messages">
            {messages.length === 0 && (
              <div className="help-panel__hint">
                <p>{t('help.welcome')}</p>
                <ul>
                  <li>{t('help.exampleBrowse')}</li>
                  <li>{t('help.examplePublish')}</li>
                  <li>{t('help.exampleFindItem')}</li>
                </ul>
              </div>
            )}

            {messages.map((m) => (
              <div key={m.id} className={`help-msg help-msg--${m.role}`}>
                <p className="help-msg__text">{m.text}</p>
                {m.listings && m.listings.length > 0 && (
                  <div className="help-msg__listings">
                    {m.listings.map((l) => (
                      <ListingCard
                        key={l.id}
                        listing={{
                          id: l.id,
                          title: l.title,
                          category: l.category,
                          condition: l.condition,
                          price: l.price,
                        }}
                      />
                    ))}
                  </div>
                )}
              </div>
            ))}

            {pending && (
              <div className="help-msg help-msg--assistant help-msg--pending" aria-live="polite">
                <span className="help-msg__dot" />
                <span className="help-msg__dot" />
                <span className="help-msg__dot" />
              </div>
            )}

            {error && (
              <p className="help-msg help-msg--error" role="alert">
                {error}
              </p>
            )}
          </div>

          <form
            className="help-panel__composer"
            onSubmit={(e) => {
              e.preventDefault()
              void send()
            }}
          >
            <textarea
              ref={inputRef}
              className="help-panel__input"
              value={draft}
              onChange={(e) => setDraft(e.target.value)}
              placeholder={t('help.inputPlaceholder')}
              rows={2}
              maxLength={2000}
              disabled={pending}
              onKeyDown={(e) => {
                if (e.key === 'Enter' && !e.shiftKey) {
                  e.preventDefault()
                  void send()
                }
              }}
            />
            <button type="submit" className="help-panel__send" disabled={pending || !draft.trim()} aria-label={t('help.send')}>
              {t('help.send')}
            </button>
          </form>
        </section>
      )}

      <button type="button" className="help-bubble" onClick={() => setOpen((o) => !o)} aria-label={t('help.openBubble')} aria-expanded={open}>
        <span aria-hidden="true">?</span>
      </button>
    </div>
  )
}
