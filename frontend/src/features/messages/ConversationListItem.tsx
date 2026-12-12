import { Link } from 'react-router'
import { Avatar } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { formatDateTime } from '../listings/publicTypes'
import type { MyConversationItem } from './types'

type Props = {
  conversation: MyConversationItem
  currentUserId: string | undefined
  isActive: boolean
}

// One row in the conversations sidebar: avatar, peer name + timestamp, listing title, an
// "unread" chip when any are new, and the last message preview (with the "suspicious" tag when
// the API flagged it and I'm not the sender). An offer-opened conversation with no message
// yet shows a localized preview.
export function ConversationListItem({ conversation, currentUserId, isActive }: Props) {
  const t = useT()
  const classes = ['conv-item']
  if (conversation.unreadCount > 0) classes.push('conv-item--unread')
  if (isActive) classes.push('conv-item--active')

  return (
    <Link to={`/messages/${conversation.id}`} className={classes.join(' ')}>
      <Avatar url={conversation.otherMemberAvatarUrl} initials={initial(conversation.otherMemberName)} className="conv-item__avatar" />
      <span className="conv-item__body">
        <span className="conv-item__top">
          <strong>{conversation.otherMemberName} - </strong>
          <time>{formatDateTime(conversation.lastMessageAt)}</time>
        </span>
        <span className="conv-item__listing">{conversation.listingTitle}</span>
        {conversation.unreadCount > 0 && (
          <span className="conv-item__unread">{t('messages.unread', { count: conversation.unreadCount })}</span>
        )}
        <span className="conv-item__last">
          {conversation.lastMessageIsSuspicious && conversation.lastMessageSenderId !== currentUserId && (
            <span className="conv-item__warning">{t('messages.suspiciousShort')} </span>
          )}
          {conversation.lastMessage === null ? (
            // Opened by an offer, no message yet: the offer is shown in the conversation.
            t('messages.offerPreview')
          ) : (
            <>
              {conversation.lastMessageSenderId === currentUserId ? t('messages.you') : ''}
              {conversation.lastMessage}
            </>
          )}
        </span>
      </span>
    </Link>
  )
}

function initial(name: string): string {
  return name.slice(0, 1).toUpperCase()
}
