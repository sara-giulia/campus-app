import { useT } from '../../i18n/LanguageContext'
import { ConversationListItem } from './ConversationListItem'
import type { MyConversationItem } from './types'

type Props = {
  conversations: MyConversationItem[]
  activeId: string | undefined
  currentUserId: string | undefined
  search: string
  onSearchChange: (value: string) => void
}

export function ConversationsSidebar({ conversations, activeId, currentUserId, search, onSearchChange }: Props) {
  const t = useT()
  return (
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
            onChange={(e) => onSearchChange(e.target.value)}
            placeholder={t('messages.searchPlaceholder')}
            aria-label={t('messages.searchPlaceholder')}
          />
        </label>
      </div>
      {conversations.length === 0 ? (
        <p className="messages__no-matches">{t('messages.noSearchResults')}</p>
      ) : (
        <ul className="conv-list">
          {conversations.map((c) => (
            <ConversationListItem
              key={c.id}
              conversation={c}
              isActive={c.id === activeId}
              currentUserId={currentUserId}
            />
          ))}
        </ul>
      )}
    </aside>
  )
}
