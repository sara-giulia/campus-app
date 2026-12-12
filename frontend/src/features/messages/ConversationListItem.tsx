import { Link } from 'react-router'
import { Avatar } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { formatDateTime } from '../listings/publicTypes'
import type { MyConversationItem } from './types'

type Props = {
  conversation: MyConversationItem
  isActive: boolean
  currentUserId: string | undefined
}

export function ConversationListItem({ conversation: c, isActive, currentUserId }: Props) {
  const t = useT()
  const classes = ['conv-item']
  if (c.unreadCount > 0) classes.push('conv-item--unread')
  if (isActive) classes.push('conv-item--active')
  return (
    <li>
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
            {c.lastMessageIsSuspicious && c.lastMessageSenderId !== currentUserId && (
              <span className="conv-item__warning">{t('messages.suspiciousShort')} </span>
            )}
            {c.lastMessage === null ? (
              // Opened by an offer, no message yet: the offer is shown in the conversation.
              t('messages.offerPreview')
            ) : (
              <>
                {c.lastMessageSenderId === currentUserId ? t('messages.you') : ''}
                {c.lastMessage}
              </>
            )}
          </span>
        </span>
      </Link>
    </li>
  )
}

function initial(name: string): string {
  return name.slice(0, 1).toUpperCase()
}
