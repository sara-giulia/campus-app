import { useEffect, useMemo, useState } from 'react'
import { Link, useParams } from 'react-router'
import { api } from '../../api/client'
import { useAuth } from '../../app/auth/AuthContext'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Avatar, ButtonLink, EmptyState, Loading, PageHeader } from '../../app/ui'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { useLiveEvents } from '../live/LiveEventsContext'
import { formatDateTime } from '../listings/publicTypes'
import type { GetMyConversationsResponse, MyConversationItem } from './types'
import { ConversationPane } from './ConversationPage'
import './messages.css'
import { useT } from '../../i18n/LanguageContext'

// My conversations, as buyer and as seller, the one with the latest message first.
// Two-pane layout: the list on the left, and (when an id is in the URL) the active conversation on the right.
export function MessagesPage() {
  const t = useT()
  const { user } = useAuth()
  const { id: activeId } = useParams()
  const [data, setData] = useState<GetMyConversationsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [search, setSearch] = useState('')
  // Bumped on a live message event, so a new conversation or a new last message shows up at once,
  // on a read event, so a conversation read in another tab stops being marked, and when the stream
  // opens again after a break, so what was sent meanwhile shows up.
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

  const showSplit = data !== null && data.count > 0
  const hasActive = Boolean(activeId)

  return (
    <div className={`messages${hasActive ? ' messages--split' : ''}`}>
      {!hasActive && (
        <PageHeader eyebrow={t('myListings.eyebrow')} title={t('messages.title')} lead={t('messages.lead')} />
      )}
      {error && <Alert tone="error">{error}</Alert>}
      {!error && data === null && <Loading text={t('messages.loading')} />}
      {data !== null && data.count === 0 && !hasActive && (
        <EmptyState illustration={EMPTY_ILLUSTRATION} title={t('messages.emptyTitle')} action={<ButtonLink to="/listings">{t('messages.emptyAction')}</ButtonLink>}>
          {t('messages.emptyText')}
        </EmptyState>
      )}
      {showSplit && (
        <div className="messages__layout">
          <aside className="messages__sidebar" aria-label={t('messages.conversations')}>
            <div className="messages__sidebar-head">
              <h2 className="messages__sidebar-title">{t('messages.conversations')}</h2>
              <label className="messages__search">
                <span aria-hidden="true" className="messages__search-icon">
                  <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                    <circle cx="11" cy="11" r="7" />
                    <line x1="21" y1="21" x2="16.65" y2="16.65" />
                  </svg>
                </span>
                <input
                  type="search"
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  placeholder={t('messages.searchPlaceholder')}
                  aria-label={t('messages.searchPlaceholder')}
                />
              </label>
            </div>
            {filtered.length === 0 ? (
              <p className="messages__no-matches">{t('messages.noSearchResults')}</p>
            ) : (
              <ul className="conv-list">
                {filtered.map((c) => {
                  const classes = ['conv-item']
                  if (c.unreadCount > 0) classes.push('conv-item--unread')
                  if (c.id === activeId) classes.push('conv-item--active')
                  return (
                    <li key={c.id}>
                      <Link to={`/messages/${c.id}`} className={classes.join(' ')}>
                        <Avatar url={c.otherMemberAvatarUrl} initials={initial(c.otherMemberName)} className="conv-item__avatar" />
                        <span className="conv-item__body">
                          <span className="conv-item__top">
                            <strong>{c.otherMemberName} - </strong>
                            <time>{formatDateTime(c.lastMessageAt)}</time>
                          </span>
                          <span className="conv-item__listing">{c.listingTitle}</span>
                          {c.unreadCount > 0 && (
                            <span className="conv-item__unread">{t('messages.unread', { count: c.unreadCount })}</span>
                          )}
                          <span className="conv-item__last">
                            {c.lastMessageIsSuspicious && c.lastMessageSenderId !== user?.id && (
                              <span className="conv-item__warning">{t('messages.suspiciousShort')} </span>
                            )}
                            {c.lastMessage === null ? (
                              // Opened by an offer, no message yet: the offer is shown in the conversation.
                              t('messages.offerPreview')
                            ) : (
                              <>
                                {c.lastMessageSenderId === user?.id ? t('messages.you') : ''}
                                {c.lastMessage}
                              </>
                            )}
                          </span>
                        </span>
                      </Link>
                    </li>
                  )
                })}
              </ul>
            )}
          </aside>
          <section className="messages__pane" aria-label={t('messages.title')}>
            {activeId ? (
              <ConversationPane key={activeId} id={activeId} />
            ) : (
              <div className="messages__placeholder">
                <p>{t('messages.selectPrompt')}</p>
              </div>
            )}
          </section>
        </div>
      )}
    </div>
  )
}

function initial(name: string): string {
  return name.slice(0, 1).toUpperCase()
}
