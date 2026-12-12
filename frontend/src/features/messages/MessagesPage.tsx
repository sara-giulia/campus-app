import { useParams } from 'react-router'
import { useAuth } from '../../app/auth/AuthContext'
import { Alert, ButtonLink, EmptyState, Loading, PageHeader } from '../../app/ui'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { ConversationPane } from './ConversationPage'
import { ConversationsSidebar } from './ConversationsSidebar'
import { useMyConversations } from './useMyConversations'
import './messages.css'
import { useT } from '../../i18n/LanguageContext'

// My conversations, as buyer and as seller, the one with the latest message first.
// Two-pane layout: the list on the left, and (when an id is in the URL) the active conversation on the right.
export function MessagesPage() {
  const t = useT()
  const { user } = useAuth()
  const { id: activeId } = useParams()
  const { data, error, search, setSearch, filtered } = useMyConversations()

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
          <ConversationsSidebar
            conversations={filtered}
            activeId={activeId}
            currentUserId={user?.id}
            search={search}
            onSearchChange={setSearch}
          />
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
